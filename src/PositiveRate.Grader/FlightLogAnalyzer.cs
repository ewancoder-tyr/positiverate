using PositiveRate.Protocol;

namespace PositiveRate.Grader;

public sealed record LogEntryDraft(
    int Index,
    double StartSimS,
    double EndSimS,
    long StartWallMs,
    long EndWallMs,
    string? Departure,
    string? Arrival,
    double Seconds,
    double AirborneSeconds,
    int Landings,
    double PausedSeconds,
    double AcceleratedSeconds,
    bool EndedInAir);

/// <summary>
/// Turns a flight's whole telemetry into the stretches it was flown in, from first movement to rest. Pure, so old flights can be read again when the rules change.
/// The logbook counts recording time only (<see cref="RecordedTime"/>): this gives the time of the whole flight a recording was made on.
/// </summary>
public static class FlightLogAnalyzer
{
    public const int Version = 3;

    private const double MovingKt = 3;
    private const double MaxGapSeconds = 2;
    private const double RestSeconds = 60;
    private const double MinAirborneForEntry = 5;

    private sealed class Open(int index, TelemetrySample first)
    {
        public int Index { get; } = index;
        public TelemetrySample First { get; } = first;
        public TelemetrySample LastActive { get; set; } = first;
        public string? Departure { get; set; }
        public string? Arrival { get; set; }
        public double Seconds { get; set; }
        public double Airborne { get; set; }
        public LandingCounter Landings { get; } = new();
        public double Paused { get; set; }
        public double Accelerated { get; set; }
        public double PendingRest { get; set; }
    }

    public static IReadOnlyList<LogEntryDraft> Analyze(IReadOnlyList<TelemetrySample> samples)
    {
        var entries = new List<LogEntryDraft>();
        Open? open = null;
        var index = 0;
        TelemetrySample? previous = null;

        void Close(bool endedInAir)
        {
            if (open is not null && open.Airborne >= MinAirborneForEntry)
            {
                entries.Add(new LogEntryDraft(
                    open.Index, open.First.SimTimeS, open.LastActive.SimTimeS, open.First.WallTimeMs, open.LastActive.WallTimeMs,
                    open.Departure, open.Arrival, Math.Round(open.Seconds), Math.Round(open.Airborne), open.Landings.Landings,
                    Math.Round(open.Paused), Math.Round(open.Accelerated), endedInAir));
            }

            open = null;
        }

        foreach (var sample in samples)
        {
            var airborne = sample.OnGround == false;
            var moving = airborne || (sample.GroundSpeedKt ?? 0) >= MovingKt;

            if (previous is not null && (sample.SimTimeS < previous.SimTimeS || IntegrityTracker.IsTeleport(previous, sample)))
            {
                Close(previous.OnGround == false);
                previous = null;
            }

            if (open is null && moving && sample.Crashed != true) open = new Open(index++, sample);

            if (open is not null)
            {
                var dt = previous is null ? 0 : Math.Min(sample.SimTimeS - previous.SimTimeS, MaxGapSeconds);
                var wasAirborne = previous?.OnGround == false;

                if (sample.Paused == true)
                {
                    // The sim's clock stands still in a pause, so its length comes from the wall clock.
                    if (previous?.Paused == true) open.Paused += (sample.WallTimeMs - previous.WallTimeMs) / 1000.0;
                }
                else if (sample.SimRate is > 1.01)
                {
                    open.Accelerated += dt;
                }
                else if (moving)
                {
                    open.Seconds += dt + open.PendingRest;
                    open.PendingRest = 0;
                    if (airborne) open.Airborne += dt;
                }
                else
                {
                    open.PendingRest += dt;
                }

                open.Landings.Take(sample, dt, wasAirborne);

                if (sample.AirportIdent is { } ident)
                {
                    open.Departure ??= ident;
                    open.Arrival = ident;
                }

                if (moving) open.LastActive = sample;

                var shutDown = !moving && sample.EngineRunning == false;
                // A crash ends the flight where it happened: the sim's flight model stops, and its readings freeze.
                if (open.PendingRest >= RestSeconds || shutDown || sample.Crashed == true) Close(false);
            }

            previous = sample;
        }

        Close(previous?.OnGround == false);
        return entries;
    }
}
