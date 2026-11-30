using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using PositiveRate.Protocol;

namespace PositiveRate.Connector;

/// <summary>
/// Sends the server the sim's ground heights around the aircraft, a square degree at a time: the square it is in and the eight
/// around it, since the replay's map reaches well past the square below. Each square goes once per connection, one at a time,
/// after the samples, so the flight's stream is never held up. A square the sim has no heights for is skipped.
/// </summary>
public sealed class TerrainFeed(ITerrainSource source, Func<ConnectorMessage, CancellationToken, Task> send, ILogger log)
{
    private readonly HashSet<(int South, int West)> _asked = [];
    private readonly Channel<(int South, int West)> _queue = Channel.CreateUnbounded<(int, int)>(new UnboundedChannelOptions { SingleReader = true });
    private (int South, int West)? _current;

    /// <summary>Cheap unless the aircraft has moved into another square.</summary>
    public void Notice(double? latDeg, double? lonDeg)
    {
        if (latDeg is not { } lat || lonDeg is not { } lon || double.IsNaN(lat) || double.IsNaN(lon)) return;
        var square = ((int)Math.Floor(lat), (int)Math.Floor(lon));
        if (square == _current) return;
        _current = square;

        foreach (var (south, west) in Around(square.Item1, square.Item2))
        {
            if (_asked.Add((south, west))) _queue.Writer.TryWrite((south, west));
        }
    }

    /// <summary>The square first, then its neighbors; longitude wraps at the date line, and nothing lies beyond the poles.</summary>
    public static IEnumerable<(int South, int West)> Around(int south, int west)
    {
        yield return (south, west);
        for (var dy = -1; dy <= 1; dy++)
        {
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var s = south + dy;
                if (s < -90 || s > 89) continue;
                yield return (s, ((west + dx + 180) % 360 + 360) % 360 - 180);
            }
        }
    }

    public async Task RunAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var (south, west) in _queue.Reader.ReadAllAsync(ct)) await SendAsync(south, west, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // The connection ended; squares not yet sent go on the next flight.
        }
    }

    private async Task SendAsync(int south, int west, CancellationToken ct)
    {
        try
        {
            if (await source.ReadAsync(south, west, ct) is not { } grid || grid.Meters.Length > TerrainHeights.MaxCount) return;
            await send(new TerrainMessage(grid.SouthDeg, grid.WestDeg, grid.Width, grid.Height, TerrainHeights.Encode(grid.Meters)), ct);
        }
        catch (Exception e) when (e is not OutOfMemoryException and not OperationCanceledException)
        {
            // A scenery file that can't be read costs only that square's terrain in the replay, which then uses the online heights.
            log.LogInformation("Could not read the sim's terrain at {South} {West}: {Problem}", south, west, e.Message);
        }
    }
}
