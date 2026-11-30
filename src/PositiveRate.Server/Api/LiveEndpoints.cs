using System.Net.WebSockets;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Json;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace PositiveRate.Server;

public static class LiveEndpoints
{
    /// <summary>How often the stream looks for something new to send. A flight changes about once a second.</summary>
    private static readonly TimeSpan StreamInterval = TimeSpan.FromMilliseconds(200);

    public static void MapLive(this IEndpointRouteBuilder api)
    {
        api.MapGet("/live", (HttpContext context, LiveStates states, ICurrentUser user) => states.For(user.UserId, context.DeviceId()).State);
        api.Map("/live/stream", Stream);
    }

    /// <summary>
    /// The live state over a WebSocket, each time it changes. Not server-sent events: a browser allows a site only six of those
    /// at once across all its tabs, and every open page holds one, so a seventh tab would never load.
    /// </summary>
    private static async Task Stream(HttpContext context, LiveStates states, ICurrentUser user, IOptions<JsonOptions> json, IHostApplicationLifetime lifetime)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        // Browsers let any web site open a WebSocket to any other, so only the school's own pages may listen.
        if (SameOriginGuard.ComesFromAnotherSite(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        // A stream never ends on its own, so it also ends when the server is stopping. Otherwise an open page holds the shutdown up until its time limit.
        using var ending = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
        var ct = ending.Token;
        var closed = UntilClosedAsync(socket, ending);

        var deviceId = context.DeviceId();
        LiveStateKey? sent = null;
        try
        {
            while (!ct.IsCancellationRequested)
            {
                var (state, key) = states.For(user.UserId, deviceId);
                if (key == sent)
                {
                    await Task.Delay(StreamInterval, ct);
                    continue;
                }

                await socket.SendAsync(JsonSerializer.SerializeToUtf8Bytes(state, json.Value.SerializerOptions), WebSocketMessageType.Text, true, ct);
                sent = key;
            }
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException)
        {
            // The page was closed, or the server is stopping.
        }

        await ending.CancelAsync();
        await closed;
    }

    /// <summary>The page sends nothing, so the only thing to read is its goodbye. Reading it is how a closed page is noticed.</summary>
    private static async Task UntilClosedAsync(WebSocket socket, CancellationTokenSource ending)
    {
        var buffer = new byte[256];
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                var received = await socket.ReceiveAsync(buffer, ending.Token);
                if (received.MessageType == WebSocketMessageType.Close) break;
            }
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException)
        {
            // Gone without a goodbye.
        }

        await ending.CancelAsync();
    }
}
