using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Text.Json;

namespace PositiveRate.Connector;

public sealed class NoFlightLoadedException() : Exception("X-Plane has no flight loaded yet.");

/// <summary>X-Plane's built-in web API.</summary>
internal sealed class XPlaneApi(string baseUrl, HttpClient http)
{
    private const double CommandSeconds = 0.1;

    private readonly string _base = baseUrl.TrimEnd('/');
    private readonly ConcurrentDictionary<string, long> _ids = new();

    public Uri WebSocketUrl => new(_base.Replace("http", "ws", StringComparison.OrdinalIgnoreCase) + "/api/v3");

    /// <summary>Dataref ids are only valid for one X-Plane session, so they are looked up again for each one.</summary>
    public void ForgetIds() => _ids.Clear();

    /// <summary>Names this X-Plane doesn't know are left out.</summary>
    public async Task<Dictionary<string, long>> FindIdsAsync(IEnumerable<string> names, CancellationToken ct)
    {
        var found = new Dictionary<string, long>();
        foreach (var name in names)
        {
            if (await FindIdAsync("datarefs", name, ct) is { } id) found[name] = _ids[name] = id;
        }

        return found;
    }

    public async Task<double> ReadAsync(string dataref, CancellationToken ct)
    {
        using var value = await ValueAsync(dataref, ct);
        return value.RootElement.GetProperty("data").GetDouble();
    }

    public async Task<double> ReadAsync(string dataref, int index, CancellationToken ct)
    {
        using var value = await ValueAsync(dataref, ct);
        return value.RootElement.GetProperty("data")[index].GetDouble();
    }

    /// <summary>X-Plane sends text as bytes.</summary>
    public async Task<string> ReadTextAsync(string dataref, CancellationToken ct)
    {
        using var value = await ValueAsync(dataref, ct);
        return Encoding.UTF8.GetString(Convert.FromBase64String(value.RootElement.GetProperty("data").GetString() ?? "")).TrimEnd('\0', ' ');
    }

    /// <summary>Asks X-Plane for a new flight, described as its flight initialization API takes it.</summary>
    /// <returns>Nothing when the flight was started. Otherwise X-Plane's error code, or "unsupported" from an X-Plane that has no such request.</returns>
    public async Task<string?> StartFlightAsync(object flight, CancellationToken ct)
    {
        using var body = new StringContent(JsonSerializer.Serialize(new { data = flight }), Encoding.UTF8, "application/json");
        using var response = await http.PostAsync($"{_base}/api/v3/flight", body, ct);
        if (response.IsSuccessStatusCode) return null;
        if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.MethodNotAllowed) return "unsupported";

        try
        {
            using var answer = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
            return answer.RootElement.TryGetProperty("error_code", out var code) ? code.GetString() ?? "unknown" : "unknown";
        }
        catch (JsonException)
        {
            return "unknown";
        }
    }

    public async Task WriteAsync(string dataref, object value, CancellationToken ct)
    {
        using var body = new StringContent(JsonSerializer.Serialize(new { data = value }), Encoding.UTF8, "application/json");
        using var response = await http.PatchAsync($"{_base}/api/v3/datarefs/{await IdAsync(dataref, ct)}/value", body, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task RunCommandAsync(string command, CancellationToken ct)
    {
        var id = await FindIdAsync("commands", command, ct) ?? throw new InvalidOperationException($"X-Plane has no command {command}.");
        using var body = new StringContent(JsonSerializer.Serialize(new { duration = CommandSeconds }), Encoding.UTF8, "application/json");
        using var response = await http.PostAsync($"{_base}/api/v3/command/{id}/activate", body, ct);
        response.EnsureSuccessStatusCode();
    }

    private async Task<JsonDocument> ValueAsync(string dataref, CancellationToken ct) =>
        JsonDocument.Parse(await http.GetStringAsync($"{_base}/api/v3/datarefs/{await IdAsync(dataref, ct)}/value", ct));

    private async Task<long> IdAsync(string dataref, CancellationToken ct)
    {
        if (_ids.TryGetValue(dataref, out var known)) return known;

        return _ids[dataref] = await FindIdAsync("datarefs", dataref, ct) ?? throw new InvalidOperationException($"X-Plane has no dataref {dataref}.");
    }

    /// <summary>One name per request: the API documents a 404 for a single unknown name, but not for one missing from a list.</summary>
    private async Task<long?> FindIdAsync(string kind, string name, CancellationToken ct)
    {
        using var response = await http.GetAsync($"{_base}/api/v3/{kind}?filter[name]={name}", ct);
        if (response.StatusCode == HttpStatusCode.NotFound) return null;

        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        var data = doc.RootElement.GetProperty("data");
        return data.GetArrayLength() > 0 ? data[0].GetProperty("id").GetInt64() : null;
    }
}
