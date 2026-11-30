using PositiveRate.Protocol;

namespace PositiveRate.Recording;

/// <summary>
/// A stretch of one flight's telemetry: the samples with a sim time after <paramref name="AfterSimS"/>, up to and including <paramref name="UntilSimS"/>.
/// It says nothing of why the stretch matters: a school's recording of an exercise is one, and so is a whole flight.
/// </summary>
public sealed record FlightStretch(string FlightId, double AfterSimS = double.NegativeInfinity, double UntilSimS = double.PositiveInfinity);

public static class FlightStretches
{
    /// <summary>The samples of a stretch. A flight still being recorded gives what has been flushed so far.</summary>
    public static IReadOnlyList<TelemetrySample> Read(this ITelemetryStore store, FlightStretch stretch) =>
        store.Read(stretch.FlightId, stretch.AfterSimS, stretch.UntilSimS);
}
