using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>What one recording adds to the logbook.</summary>
/// <param name="Seconds">Sim time at normal speed. Paused and accelerated time is left out.</param>
public sealed record RecordedStretch(
    long StartWallMs, string? Departure, string? Arrival, double Seconds, double AirborneSeconds, int Landings,
    double PausedSeconds, double AcceleratedSeconds, bool EndedInAir);

/// <summary>
/// The logbook counts all of a recording's time, moving or not: the student chose when it began and ended.
/// Pure, so old recordings can be read again when the rules change.
/// </summary>
public static class RecordedTime
{
    public const int Version = 1;

    /// <summary>A longer step between two samples is a break in the telemetry, not time flown.</summary>
    private const double MaxGapSeconds = 2;

    /// <returns>Null for a recording without telemetry.</returns>
    public static RecordedStretch? Of(IReadOnlyList<TelemetrySample> samples)
    {
        if (samples.Count == 0) return null;

        double seconds = 0, airborne = 0, paused = 0, accelerated = 0;
        string? departure = null, arrival = null;
        var landings = new LandingCounter();
        TelemetrySample? previous = null;
        foreach (var sample in samples)
        {
            var dt = previous is null ? 0 : Math.Clamp(sample.SimTimeS - previous.SimTimeS, 0, MaxGapSeconds);
            if (sample.Paused == true)
            {
                // The sim's clock stands still in a pause, so its length comes from the wall clock.
                if (previous?.Paused == true) paused += (sample.WallTimeMs - previous.WallTimeMs) / 1000.0;
            }
            else if (sample.SimRate is > 1.01)
            {
                accelerated += dt;
            }
            else
            {
                seconds += dt;
                if (sample.OnGround == false) airborne += dt;
            }

            landings.Take(sample, dt, previous?.OnGround == false);
            if (sample.AirportIdent is { } ident)
            {
                departure ??= ident;
                arrival = ident;
            }

            previous = sample;
        }

        return new RecordedStretch(
            samples[0].WallTimeMs, departure, arrival, Math.Round(seconds), Math.Round(airborne), landings.Landings,
            Math.Round(paused), Math.Round(accelerated), samples[^1].OnGround == false);
    }
}
