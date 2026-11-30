using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PositiveRate.Protocol;

namespace PositiveRate.Connector;

public interface ITelemetrySource
{
    string Description { get; }

    string? Aircraft { get; }

    /// <summary>Yields samples for one continuous flight and ends when the source goes away.</summary>
    IAsyncEnumerable<TelemetrySample> ReadAsync(CancellationToken ct);

    /// <returns>A short description of where the aircraft was placed.</returns>
    Task<string> SetUpFlightAsync(SetUpFlightMessage request, CancellationToken ct);

    /// <summary>Changes the weather only, never the aircraft.</summary>
    /// <returns>A short description of the weather that was set.</returns>
    Task<string> SetWeatherAsync(SetWeatherMessage request, CancellationToken ct);

    /// <summary>Starts a new flight in the sim, in the same aircraft, cold and dark at the place asked for.</summary>
    /// <returns>A short description of where the flight was started.</returns>
    Task<string> StartFlightAsync(StartFlightMessage request, CancellationToken ct);

    Task FailSystemsAsync(IReadOnlyList<SimSystem> systems, CancellationToken ct);

    Task RepairSystemsAsync(IReadOnlyList<SimSystem> systems, CancellationToken ct);
}

/// <summary>Where the server is, and what this connector lets a server change in the sim. Each kind of change has its own permission.</summary>
public sealed record ConnectorOptions(string ServerUrl, bool AllowSetUp, bool AllowWeather = false, bool AllowFailures = false, bool AllowStartFlight = false);

/// <summary>Streams one source to the server, reconnecting for as long as it runs.</summary>
public sealed class ConnectorRunner(ITelemetrySource source, ConnectorOptions options, ILogger<ConnectorRunner> log, ITerrainSource? terrain = null) : IDisposable
{
    private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(3);

    private readonly SemaphoreSlim _sendGate = new(1, 1);
    private string? _lastProblem;

    /// <summary>Changes to the sim are made one after another: two at once would interleave their writes.</summary>
    private Task _lastChange = Task.CompletedTask;

    public void Dispose() => _sendGate.Dispose();

    public async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await StreamFlightAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                // The sim being closed is the normal idle state, so each distinct problem is logged once.
                if (ex.Message != _lastProblem) log.LogInformation("Waiting for X-Plane or the server: {Problem}", ex.Message);
                _lastProblem = ex.Message;
            }

            await Task.Delay(RetryDelay, ct).ContinueWith(_ => { }, CancellationToken.None);
        }
    }

    private async Task StreamFlightAsync(CancellationToken ct)
    {
        using var flightCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        ClientWebSocket? server = null;
        Task? receiving = null;
        TerrainFeed? terrainFeed = null;
        Task? sendingTerrain = null;
        try
        {
            await foreach (var sample in source.ReadAsync(flightCts.Token))
            {
                if (server is null)
                {
                    server = new ClientWebSocket();
                    await server.ConnectAsync(new Uri(options.ServerUrl), flightCts.Token);
                    await SendAsync(server, new HelloMessage(ProtocolInfo.Version, source.Description, source.Aircraft), flightCts.Token);
                    receiving = ReceiveFromServerAsync(server, flightCts.Token);
                    if (terrain is not null)
                    {
                        var socket = server;
                        terrainFeed = new TerrainFeed(terrain, (message, token) => SendAsync(socket, message, token), log);
                        sendingTerrain = terrainFeed.RunAsync(flightCts.Token);
                    }

                    _lastProblem = null;
                    log.LogInformation("Streaming telemetry to {Server}", options.ServerUrl);
                }

                await SendAsync(server, new SampleMessage(sample), flightCts.Token);
                terrainFeed?.Notice(sample.LatitudeDeg, sample.LongitudeDeg);
            }
        }
        finally
        {
            flightCts.Cancel();
            if (receiving is not null) await receiving.ContinueWith(_ => { }, CancellationToken.None);
            if (sendingTerrain is not null) await sendingTerrain.ContinueWith(_ => { }, CancellationToken.None);
            server?.Dispose();
        }
    }

    private async Task SendAsync(ClientWebSocket socket, ConnectorMessage message, CancellationToken ct)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, ProtocolInfo.Json);
        await _sendGate.WaitAsync(ct);
        try
        {
            await socket.SendAsync(bytes, WebSocketMessageType.Text, true, ct);
        }
        finally
        {
            _sendGate.Release();
        }
    }

    private const string SetUpNotAllowed = "This connector is set not to place the aircraft.";
    private const string WeatherNotAllowed = "This connector is set not to change the weather.";
    private const string StartFlightNotAllowed = "This connector is set not to start a new flight in the sim.";
    private const string FailuresNotAllowed = "This connector is set not to fail systems of the aircraft.";

    private async Task ApplySetUpAsync(ClientWebSocket socket, SetUpFlightMessage request, CancellationToken ct)
    {
        var (ok, note) = options.AllowSetUp ? await TryAsync("Set up", () => source.SetUpFlightAsync(request, ct)) : (false, SetUpNotAllowed);
        await SendAsync(socket, new SetUpResultMessage(ok, note), ct);
    }

    private async Task ApplyWeatherAsync(ClientWebSocket socket, SetWeatherMessage request, CancellationToken ct)
    {
        var (ok, note) = options.AllowWeather ? await TryAsync("Setting the weather", () => source.SetWeatherAsync(request, ct)) : (false, WeatherNotAllowed);
        await SendAsync(socket, new WeatherResultMessage(ok, note), ct);
    }

    private async Task ApplyStartFlightAsync(ClientWebSocket socket, StartFlightMessage request, CancellationToken ct)
    {
        var (ok, note) = options.AllowStartFlight ? await TryAsync("Starting a new flight", () => source.StartFlightAsync(request, ct)) : (false, StartFlightNotAllowed);
        await SendAsync(socket, new StartFlightResultMessage(ok, note), ct);
    }

    /// <summary>The server hears back only when it didn't work: a failure that worked shows in the telemetry.</summary>
    private async Task ApplyFailuresAsync(ClientWebSocket socket, string what, Func<Task> change, CancellationToken ct)
    {
        var (ok, note) = options.AllowFailures ? await TryAsync(what, async () => { await change(); return ""; }) : (false, FailuresNotAllowed);
        if (!ok) await SendAsync(socket, new FailureResultMessage(false, note), ct);
    }

    /// <summary>A change that can't be made is a note for the student, never the end of the flight's stream.</summary>
    private Task<(bool Ok, string Note)> TryAsync(string what, Func<Task<string>> change)
    {
        // Called only from the receiving loop's own thread, so the chain needs no lock.
        var made = AfterAsync(_lastChange, what, change);
        _lastChange = made;
        return made;
    }

    private async Task<(bool Ok, string Note)> AfterAsync(Task before, string what, Func<Task<string>> change)
    {
        await before.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        try
        {
            return (true, await change());
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            log.LogWarning("{What} failed: {Problem}", what, ex.Message);
            return (false, ex.Message);
        }
    }

    /// <summary>The connector acts only on message types in the protocol's fixed list. Anything else is dropped.</summary>
    private async Task ReceiveFromServerAsync(ClientWebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[16 * 1024];
        using var text = new MemoryStream();
        while (!ct.IsCancellationRequested && socket.State == WebSocketState.Open)
        {
            text.SetLength(0);
            WebSocketReceiveResult result;
            do
            {
                result = await socket.ReceiveAsync(buffer, ct);
                if (result.MessageType == WebSocketMessageType.Close) return;
                text.Write(buffer, 0, result.Count);
            }
            while (!result.EndOfMessage);

            try
            {
                var message = JsonSerializer.Deserialize<ServerMessage>(text.GetBuffer().AsSpan(0, (int)text.Length), ProtocolInfo.Json);
                switch (message)
                {
                    case RejectedMessage rejected:
                        log.LogWarning("Server rejected this connector: {Reason}", rejected.Reason);
                        break;
                    case SetUpFlightMessage setUp:
                        _ = ApplySetUpAsync(socket, setUp, ct);
                        break;
                    case SetWeatherMessage weather:
                        _ = ApplyWeatherAsync(socket, weather, ct);
                        break;
                    case StartFlightMessage flight:
                        _ = ApplyStartFlightAsync(socket, flight, ct);
                        break;
                    case FailSystemsMessage fail:
                        _ = ApplyFailuresAsync(socket, "Failing a system", () => source.FailSystemsAsync(fail.Systems, ct), ct);
                        break;
                    case RepairSystemsMessage repair:
                        _ = ApplyFailuresAsync(socket, "Repairing a system", () => source.RepairSystemsAsync(repair.Systems, ct), ct);
                        break;
                    case WelcomeMessage:
                        break;
                }
            }
            catch (Exception ex) when (ex is JsonException or NotSupportedException)
            {
                log.LogDebug("Ignored an unknown server message.");
            }
        }
    }
}
