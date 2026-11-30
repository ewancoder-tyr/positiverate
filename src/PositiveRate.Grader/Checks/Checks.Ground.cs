using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>Positions as metres east and north of the first one: flat ground, which is exact enough over an apron or a runway.</summary>
internal static class GroundTrack
{
    private const double MetersPerDegree = 111_320;

    public static List<(double East, double North)> Of(IReadOnlyList<TelemetrySample> samples)
    {
        var placed = samples.Where(s => s.LatitudeDeg is not null && s.LongitudeDeg is not null).ToList();
        if (placed.Count == 0) return [];

        var (lat0, lon0) = (placed[0].LatitudeDeg!.Value, placed[0].LongitudeDeg!.Value);
        var shrink = Math.Cos(lat0 * Math.PI / 180);
        return placed.Select(s => ((s.LongitudeDeg!.Value - lon0) * MetersPerDegree * shrink, (s.LatitudeDeg!.Value - lat0) * MetersPerDegree)).ToList();
    }

    public static double Distance((double East, double North) a, (double East, double North) b) =>
        Math.Sqrt(Math.Pow(a.East - b.East, 2) + Math.Pow(a.North - b.North, 2));
}

/// <summary>A check on the path over the ground during a stretch of the task, in metres.</summary>
public abstract record TrackCheck : ScopedCheck
{
    public required double Limit { get; init; }

    /// <summary>The best the aircraft can do, which scores 100. Left out, it is zero.</summary>
    public double Ideal { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var limit = Limit * context.Strictness.For(Category);
        var expected = $"{Expected} {Trimmed(limit)} m";
        var track = GroundTrack.Of(Samples(context));
        if (track.Count == 0) return Result(expected, "Not measured", CheckStatus.NotChecked, null);

        var meters = Measured(track);
        return LowerIsBetter(expected, meters, $"{Beside(meters, limit, 1)} m", limit, Ideal);
    }

    protected abstract string Expected { get; }

    protected abstract double Measured(List<(double East, double North)> track);
}

[SpecType("strayed", "The aircraft stays within the limit, in metres, of where the stretch began: the space a turn on the ground takes.")]
public sealed record StrayedCheck : TrackCheck
{
    protected override string Expected => "Within";

    protected override double Measured(List<(double East, double North)> track) => track.Max(p => GroundTrack.Distance(p, track[0]));
}

[SpecType("closed", "The stretch ends within the limit, in metres, of where it began: a circle or a square that closes.")]
public sealed record ClosedCheck : TrackCheck
{
    protected override string Expected => "Ended within";

    protected override double Measured(List<(double East, double North)> track) => GroundTrack.Distance(track[^1], track[0]);
}

[SpecType("maxDiff", "The field and the one named in 'other' stay within the limit of each other. Both are ratios, shown as percent: two toe brakes pressed evenly.")]
public sealed record MaxDiffCheck : LimitCheck
{
    public required TelemetryField Other { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var limit = ScaledLimit(context);
        var expected = $"Within {limit * 100:0}% of each other";
        var apart = Samples(context).Select(s => Field.Read(s) - Other.Read(s)).Where(d => d is not null).Select(d => Math.Abs(d!.Value)).ToList();
        if (apart.Count == 0) return NotReported(expected);

        return Scored(expected, apart.Max(), $"Up to {apart.Max() * 100:0}% apart", limit);
    }
}

[SpecType("maxDuration", "The stretch took no longer than the limit, in seconds: a firm stop.")]
public sealed record MaxDurationCheck : ScopedCheck
{
    public required double Limit { get; init; }

    /// <summary>The shortest the aircraft can do, which scores 100. Left out, it is zero.</summary>
    public double Ideal { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var limit = Limit * context.Strictness.For(Category);
        var expected = $"Within {Trimmed(limit)} s";
        var samples = Samples(context);
        // Until the step that ends the stretch is done, the time is still running.
        if (samples.Count == 0 || (Step is not null && context.StepEnds?.ContainsKey(Step) != true)) return Result(expected, "Not measured", CheckStatus.NotChecked, null);

        var seconds = samples[^1].SimTimeS - samples[0].SimTimeS;
        return LowerIsBetter(expected, seconds, $"{Beside(seconds, limit, 1)} s", limit, Ideal);
    }
}
