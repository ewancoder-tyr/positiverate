using PositiveRate.Protocol;

namespace PositiveRate.Recording;

public interface ITelemetryWriter : IDisposable
{
    void Append(TelemetrySample sample);
    void Flush();
}

/// <summary>Raw telemetry, one recording per flight, kept for good so any flight can be graded or analyzed again.</summary>
public interface ITelemetryStore
{
    ITelemetryWriter OpenWriter(string flightId, RecordingHeader header);

    RecordingHeader? ReadHeader(string flightId);

    /// <summary>The samples with a sim time after <paramref name="afterSimS"/> and up to <paramref name="untilSimS"/>. A flight still being recorded gives what has been flushed so far.</summary>
    IReadOnlyList<TelemetrySample> Read(string flightId, double afterSimS = double.NegativeInfinity, double untilSimS = double.PositiveInfinity);
    void Delete(string flightId);

    bool Exists(string flightId);

    /// <summary>How many bytes the flight's recording takes as it is kept, 0 when there is none.</summary>
    long Size(string flightId);

    /// <summary>The flight's recording exactly as it is kept, to be copied elsewhere whole. Null when there is none.</summary>
    Stream? OpenKept(string flightId);

    /// <summary>
    /// A stretch of the flight's recording as a recording of its own, in the form it is kept: the flight's header, then only the stretch's samples.
    /// False, with nothing written, when the flight has no recording.
    /// </summary>
    bool CopyStretch(FlightStretch stretch, Stream into);

    /// <summary>Puts back a recording copied with <see cref="OpenKept"/>. A flight that already has one keeps its own.</summary>
    void RestoreKept(string flightId, Stream kept);
}
