using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>Reads the telemetry a recording was graded on, also while its flight is still being flown.</summary>
public sealed class AttemptSamples(ITelemetryStore telemetry, LiveFlights live)
{
    /// <summary>How far, in sim seconds, the telemetry may stop short of either end of a recording and still count as all of it.</summary>
    private const double CoverSlackS = 5;

    public IReadOnlyList<TelemetrySample> For(Attempt attempt)
    {
        // A flight in progress holds its latest samples in memory until they are written out.
        live.Find(attempt.FlightId)?.FlushTelemetry();
        return telemetry.Read(attempt.Stretch());
    }

    /// <summary>False when a backup made without replays left the flight's telemetry out.</summary>
    public bool Kept(Attempt attempt) => telemetry.Exists(attempt.FlightId);

    /// <summary>
    /// Whether the samples hold the whole of a finished recording. Only then may it be graded again:
    /// a grade from part of a flight, or from none, would replace the one given when it was flown.
    /// </summary>
    public static bool Cover(Attempt attempt, IReadOnlyList<TelemetrySample> samples) =>
        samples.Count > 0 && attempt.EndSimS is { } end
        && samples[0].SimTimeS <= attempt.StartSimS + CoverSlackS
        && samples[^1].SimTimeS >= end - CoverSlackS;
}
