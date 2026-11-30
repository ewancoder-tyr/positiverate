using PositiveRate.Protocol;

namespace PositiveRate.Recording;

/// <summary>
/// Writes one flight's telemetry as it arrives, a sample at a time, and puts it on disk every few seconds.
/// It has no lock of its own: whoever owns it calls it from one thread at a time.
/// </summary>
public sealed class FlightRecorder(ITelemetryWriter writer) : IDisposable
{
    /// <summary>Five seconds of flight at ten samples a second: the most a reader of the file is ever behind without asking for a flush.</summary>
    private const int FlushEverySamples = 50;

    private bool _closed;

    /// <summary>How many samples were taken since the last one written out. Zero right after a flush.</summary>
    public int Unflushed { get; private set; }

    public static FlightRecorder Begin(ITelemetryStore store, string flightId, string source, string? aircraft, DateTimeOffset startedAt) =>
        new(store.OpenWriter(flightId, RecordingHeader.Of(source, aircraft, startedAt)));

    public void Take(TelemetrySample sample)
    {
        writer.Append(sample);
        if (++Unflushed >= FlushEverySamples) Flush();
    }

    /// <summary>Writes out the samples still held in memory, so that reading the flight gives everything flown so far. Does nothing once the flight has ended.</summary>
    public void Flush()
    {
        if (_closed) return;

        writer.Flush();
        Unflushed = 0;
    }

    public void Dispose()
    {
        if (_closed) return;

        writer.Dispose();
        _closed = true;
    }
}
