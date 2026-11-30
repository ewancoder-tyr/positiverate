using System.Globalization;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using PositiveRate.Protocol;

namespace PositiveRate.Connector;

/// <summary>Telemetry from X-Plane's built-in web API.</summary>
public sealed class XPlaneSource : ITelemetrySource
{
    private const int ReceiveBufferBytes = 64 * 1024;
    private const int SubscribeRequestId = 1;

    /// <summary>A paused sim still sends ten updates a second, all alike. One a second keeps the connection and the pause on record.</summary>
    private const long PausedSampleEveryMs = 1000;

    private readonly XPlaneApi _api;
    private readonly RunwayTracker? _runways;
    private readonly XPlanePositioner _positioner;
    private readonly XPlaneWeather _weather;
    private readonly XPlaneFailures _failures;
    private readonly XPlaneFlightStart _flightStart;
    private readonly TimeProvider _clock;

    public XPlaneSource(string xplaneUrl, HttpClient http, AirportDatabase? airports = null, TimeProvider? clock = null)
    {
        _api = new XPlaneApi(xplaneUrl, http);
        _runways = airports is null ? null : new RunwayTracker(airports);
        _positioner = new XPlanePositioner(_api, airports, _runways);
        _weather = new XPlaneWeather(_api, _runways);
        _failures = new XPlaneFailures(_api);
        _flightStart = new XPlaneFlightStart(_api, airports);
        _clock = clock ?? TimeProvider.System;
    }

    public string Description => "xplane-web-api";

    public string? Aircraft { get; private set; }

    public Task<string> SetUpFlightAsync(SetUpFlightMessage request, CancellationToken ct) => _positioner.SetUpFlightAsync(request, ct);

    public Task<string> SetWeatherAsync(SetWeatherMessage request, CancellationToken ct) => _weather.SetAsync(request, ct);

    public Task<string> StartFlightAsync(StartFlightMessage request, CancellationToken ct) => _flightStart.StartAsync(request, ct);

    public Task FailSystemsAsync(IReadOnlyList<SimSystem> systems, CancellationToken ct) => _failures.FailAsync(systems, ct);

    public Task RepairSystemsAsync(IReadOnlyList<SimSystem> systems, CancellationToken ct) => _failures.RepairAsync(systems, ct);

    public async IAsyncEnumerable<TelemetrySample> ReadAsync([EnumeratorCancellation] CancellationToken ct)
    {
        _api.ForgetIds();
        var ids = await _api.FindIdsAsync(XPlaneTelemetryMap.Subscriptions.Select(s => s.Name), ct);
        if (XPlaneTelemetryMap.Required.Any(name => !ids.ContainsKey(name))) throw new NoFlightLoadedException();

        using var socket = new ClientWebSocket();
        await socket.ConnectAsync(_api.WebSocketUrl, ct);
        var subscribed = XPlaneTelemetryMap.Subscriptions.Where(s => ids.ContainsKey(s.Name)).ToDictionary(s => ids[s.Name]);
        await SubscribeAsync(socket, subscribed, ct);

        var values = new DatarefValues();
        long? lastPausedMs = null;
        while (!ct.IsCancellationRequested)
        {
            var update = await ReceiveAsync(socket, ct);
            if (update is null) yield break;

            if (!Merge(update, subscribed, values) || XPlaneTelemetryMap.Build(values, _clock.GetUtcNow().ToUnixTimeMilliseconds()) is not { } sample) continue;
            if (IsRepeatOfPause(sample, lastPausedMs)) continue;

            lastPausedMs = sample.Paused == true ? sample.WallTimeMs : null;
            yield return WithRunway(sample);
        }
    }

    /// <summary>Whether this sample repeats a pause reported less than a second ago. The first paused sample and the first after the pause always go out.</summary>
    internal static bool IsRepeatOfPause(TelemetrySample sample, long? lastPausedMs) =>
        sample.Paused == true && lastPausedMs is { } last && sample.WallTimeMs - last < PausedSampleEveryMs;

    private TelemetrySample WithRunway(TelemetrySample sample)
    {
        if (_runways is null || sample is not { LatitudeDeg: { } latitude, LongitudeDeg: { } longitude, AltitudeFtMsl: { } altitude, HeadingDegTrue: { } heading }) return sample;

        var fix = _runways.Update(sample.SimTimeS, latitude, longitude, altitude, heading, sample.OnGround == true, sample.GroundSpeedKt ?? 0);
        return fix is null ? sample : RunwayWind.Apply(sample, fix.HeadingTrue) with
        {
            AirportIdent = fix.Airport,
            RunwayName = fix.Runway,
            CenterlineOffsetM = fix.CenterlineOffsetM,
            RunwayAlongM = fix.AlongM,
            HeightAboveRunwayFt = fix.HeightFt,
            GlidepathDeg = fix.GlidepathDeg,
            RunwayLengthM = fix.LengthM,
        };
    }

    private static async Task SubscribeAsync(ClientWebSocket socket, Dictionary<long, (string Name, int[]? Indices)> subscribed, CancellationToken ct)
    {
        var datarefs = subscribed.Select(s => s.Value.Indices is { } index ? (object)new { id = s.Key, index } : new { id = s.Key }).ToArray();
        var json = JsonSerializer.Serialize(new { req_id = SubscribeRequestId, type = "dataref_subscribe_values", @params = new { datarefs } });
        await socket.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, ct);
    }

    private static async Task<string?> ReceiveAsync(ClientWebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[ReceiveBufferBytes];
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close) return null;

            message.Write(buffer, 0, result.Count);
            if (result.EndOfMessage) return Encoding.UTF8.GetString(message.GetBuffer(), 0, (int)message.Length);
        }
    }

    /// <summary>True when the message brought new values.</summary>
    internal bool Merge(string message, IReadOnlyDictionary<long, (string Name, int[]? Indices)> subscribed, DatarefValues values)
    {
        using var doc = JsonDocument.Parse(message);
        var root = doc.RootElement;
        var type = root.GetProperty("type").GetString();
        if (type == "result")
        {
            if (root.TryGetProperty("success", out var ok) && !ok.GetBoolean())
                throw new InvalidOperationException($"X-Plane refused the subscription: {root.GetRawText()}");
            return false;
        }

        if (type != "dataref_update_values") return false;

        foreach (var entry in root.GetProperty("data").EnumerateObject())
        {
            if (!long.TryParse(entry.Name.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var id)) continue;
            if (!subscribed.TryGetValue(id, out var dataref)) continue;

            if (XPlaneTelemetryMap.TextDatarefs.Contains(dataref.Name))
            {
                if (DecodeText(entry.Value) is not { } text) continue;

                values.Set(new Dataref(dataref.Name), text);
                if (dataref.Name == XPlaneTelemetryMap.AircraftName.Name) Aircraft = text;
            }
            else
            {
                Store(entry.Value, dataref.Name, dataref.Indices, values);
            }
        }

        return true;
    }

    /// <summary>An array arrives as the elements asked for, in order. A single element may arrive as a plain number.</summary>
    private static void Store(JsonElement value, string name, int[]? indices, DatarefValues values)
    {
        if (value.ValueKind == JsonValueKind.Number)
        {
            values.Set(new Dataref(name, indices?[0]), value.GetDouble());
            return;
        }

        if (value.ValueKind != JsonValueKind.Array || indices is null) return;

        var position = 0;
        foreach (var item in value.EnumerateArray())
        {
            if (position < indices.Length && item.ValueKind == JsonValueKind.Number) values.Set(new Dataref(name, indices[position]), item.GetDouble());
            position++;
        }
    }

    /// <summary>Text datarefs arrive as base64 bytes, padded with zeros.</summary>
    private static string? DecodeText(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.String) return null;
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(element.GetString()!)).TrimEnd('\0', ' ');
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
