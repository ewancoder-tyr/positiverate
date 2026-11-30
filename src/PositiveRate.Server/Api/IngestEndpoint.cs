using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>Where connectors deliver telemetry. One WebSocket connection is one flight.</summary>
public sealed class IngestEndpoint(LiveFlights live, ICurrentUser user, IHostApplicationLifetime lifetime, TerrainTiles terrain)
{
    private const int ReceiveBufferBytes = 16 * 1024;

    /// <summary>
    /// A sample is about 10 KB, and a square of the sim's terrain at most about 4 MB (1201² heights that don't deflate at all, in base 64).
    /// Anything beyond that is neither, and is not worth the memory.
    /// </summary>
    private const int MaxMessageBytes = 4 * 1024 * 1024 + 64 * 1024;

    public async Task HandleAsync(HttpContext context)
    {
        if (!context.WebSockets.IsWebSocketRequest || CameFromAWebPage(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        // A connector stays connected for the whole flight, so a stopping server ends the flight here rather than waiting out its shutdown time limit.
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
        var ct = ending.Token;
        FlightSession? session = null;
        HelloMessage? hello = null;
        // A socket takes one send at a time, and the session sends from the thread of whoever asked.
        using var sending = new SemaphoreSlim(1, 1);

        try
        {
            while (await ReceiveAsync(socket, ct) is { } text)
            {
                switch (JsonSerializer.Deserialize<ConnectorMessage>(text, ProtocolInfo.Json))
                {
                    case HelloMessage h when h.ProtocolVersion != ProtocolInfo.Version:
                        await SendAsync(socket, new RejectedMessage($"Server speaks protocol {ProtocolInfo.Version}, connector speaks {h.ProtocolVersion}."), ct);
                        return;
                    case HelloMessage h:
                        hello = h;
                        await SendAsync(socket, new WelcomeMessage(ProtocolInfo.Version), ct);
                        break;
                    case SetUpResultMessage result when session is not null:
                        session.SetUpAnswered(result);
                        break;
                    case WeatherResultMessage result when session is not null:
                        session.WeatherAnswered(result);
                        break;
                    case StartFlightResultMessage result when session is not null:
                        session.StartFlightAnswered(result);
                        break;
                    case FailureResultMessage result when session is not null:
                        session.FailureAnswered(result);
                        break;
                    case TerrainMessage square when hello is not null:
                        terrain.Keep(square);
                        break;
                    case SampleMessage sample when hello is not null:
                        // The flight begins with its first sample, so a connector that says hello and nothing else leaves no empty flight behind.
                        session ??= live.Begin(user.UserId, hello, message => SendInTurnAsync(socket, message, sending, ct));
                        session.Take(sample.Sample);
                        break;
                }
            }
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException)
        {
            // The connector went away, or the server is stopping. The flight is closed below.
        }
        finally
        {
            if (session is not null) live.End(session);
        }
    }

    /// <summary>
    /// Browsers name the page a WebSocket was opened from, and connectors don't. Without this check any web page
    /// the student has open could feed telemetry to a school running on their machine.
    /// </summary>
    private static bool CameFromAWebPage(HttpRequest request) => request.Headers.ContainsKey("Origin");

    /// <summary>The next message, or null when the connector closed the connection or sent something too large to be telemetry.</summary>
    private static async Task<string?> ReceiveAsync(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[ReceiveBufferBytes];
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close) return null;

            message.Write(buffer, 0, result.Count);
            if (message.Length > MaxMessageBytes) return null;
            if (result.EndOfMessage) return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
        }
    }

    private static async Task SendInTurnAsync(WebSocket socket, ServerMessage message, SemaphoreSlim sending, CancellationToken ct)
    {
        await sending.WaitAsync(ct);
        try
        {
            await SendAsync(socket, message, ct);
        }
        finally
        {
            sending.Release();
        }
    }

    private static Task SendAsync(WebSocket socket, ServerMessage message, CancellationToken ct) =>
        socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message, ProtocolInfo.Json), WebSocketMessageType.Text, true, ct);
}
