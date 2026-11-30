using System.Text.Json.Serialization;
using PositiveRate.Protocol;

namespace PositiveRate.Grader;

[SpecType("deviation", "The field stays within the limit of where it started.")]
public sealed record DeviationCheck : LimitCheck
{
    /// <summary>The field is a heading, so 359° and 1° are 2° apart.</summary>
    public bool Angle { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var values = Readings(context);
        var limit = ScaledLimit(context);
        var expected = $"Within {Trimmed(limit)}{UnitText}";
        var start = Start(context);
        if (values.Count == 0 || start is null) return NotReported(expected);

        context.Refs.Add(new ChartRefLine(Field.Name, start.Value, $"Start {Whole(start.Value)}"));
        var worst = values.Max(v => Angles.Apart(v, start.Value, Angle));
        return Scored(expected, worst, $"{Beside(worst, limit, 1)}{UnitText} from start", limit);
    }

    /// <summary>A check on a held stretch is measured from where that stretch began: its first reading, not an average, which would be nonsense for headings near north.</summary>
    private double? Start(CheckContext context) =>
        OwnStart && Samples(context).Count > 0 ? FirstReading(context) : context.Reference.Mean(Field);

    public override GoalStatus? Watched(CheckContext context) =>
        ReadingNow(context) is { } now && Start(context) is { } start ? GradedBand.Around(Field, start, ScaledLimit(context), now, Angle) : null;
}

[SpecType("maxAbs", "The field stays under the limit, either side of zero.")]
public sealed record MaxAbsCheck : LimitCheck
{
    /// <summary>The field is a ratio, written as percent: a pedal, a toe brake.</summary>
    public bool Percent { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var values = Readings(context);
        var limit = ScaledLimit(context);
        var expected = Percent ? $"Under {limit * 100:0}%" : $"Under {Trimmed(limit)}{UnitText}";
        if (values.Count == 0) return NotReported(expected);

        var worst = values.Max(Math.Abs);
        return Scored(expected, worst, Percent ? $"Up to {worst * 100:0}%" : $"Up to {Beside(worst, limit, limit >= 20 ? 0 : 1)}{UnitText}", limit);
    }

    public override GoalStatus? Watched(CheckContext context) =>
        ReadingNow(context) is { } now ? GradedBand.WithinOfZero(Field, ScaledLimit(context), now) : null;
}

[SpecType("band", "The field stays within the limit of a target. The target takes the direction of the maneuver. With relativeTo, the target is a change since that step was completed; with angle, a heading.")]
public sealed record BandCheck : LimitCheck
{
    public required double Target { get; init; }

    /// <summary>The target is this much away from the reading at the end of that step: "level off 400 ft above where the climb began".</summary>
    public string? RelativeTo { get; init; }

    /// <summary>The field is a heading, so 359° and 1° are 2° apart.</summary>
    public bool Angle { get; init; }

    [JsonIgnore]
    public override IEnumerable<string> StepsReferenced => RelativeTo is null ? base.StepsReferenced : base.StepsReferenced.Append(RelativeTo);

    protected override CheckResult Measure(CheckContext context)
    {
        var values = Readings(context);
        var limit = ScaledLimit(context);
        var expected = RelativeTo is null ? $"{Whole(Target)}{UnitText} ±{Trimmed(limit)}" : $"{Signed(Target)}{UnitText} ±{Trimmed(limit)}";
        if (values.Count == 0) return NotReported(expected);

        double from = 0;
        if (RelativeTo is not null)
        {
            if (AtEndOf(RelativeTo, context) is not { } reading) return Result(expected, "Not measured", CheckStatus.NotChecked, null);
            from = reading;
        }

        var target = TargetFrom(from, context);
        context.Refs.Add(new ChartRefLine(Field.Name, target, $"Target {Whole(target)}"));
        var worst = values.Max(v => Angles.Apart(v, target, Angle));
        return Scored(expected, worst, $"Off by up to {Beside(worst, limit, 1)}{UnitText}", limit);
    }

    private double TargetFrom(double from, CheckContext context)
    {
        var target = from + Target * context.Sign;
        return Angle ? (target % 360 + 360) % 360 : target;
    }

    public override GoalStatus? Watched(CheckContext context)
    {
        if (ReadingNow(context) is not { } now) return null;

        var from = RelativeTo is null ? 0 : AtEndOf(RelativeTo, context);
        return from is { } reading ? GradedBand.Around(Field, TargetFrom(reading, context), ScaledLimit(context), now, Angle) : null;
    }

    private static string Signed(double value) => value > 0 ? $"+{Whole(value)}" : Whole(value);
}

[SpecType("bandAbs", "The field stays within the limit of a target, either side of zero: a bank of 45° left or right.")]
public sealed record BandAbsCheck : LimitCheck
{
    public required double Target { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var values = Readings(context);
        var limit = ScaledLimit(context);
        var expected = $"{Whole(Target)}{UnitText} ±{Trimmed(limit)}";
        if (values.Count == 0) return NotReported(expected);

        var worst = values.Max(v => Math.Abs(Math.Abs(v) - Target));
        return Scored(expected, worst, $"Off by up to {Beside(worst, limit, 1)}{UnitText}", limit);
    }

    public override GoalStatus? Watched(CheckContext context) =>
        ReadingNow(context) is { } now ? GradedBand.AroundSize(Field, Target, ScaledLimit(context), now) : null;
}

[SpecType("maxLoss", "The field drops no more than the limit below its first reading: altitude lost in a stall recovery.")]
public sealed record MaxLossCheck : LimitCheck
{
    protected override CheckResult Measure(CheckContext context)
    {
        var values = Readings(context);
        var limit = ScaledLimit(context);
        var expected = $"Lost no more than {Trimmed(limit)}{UnitText}";
        if (values.Count == 0) return NotReported(expected);

        var lost = Math.Max(0, values[0] - values.Min());
        return Scored(expected, lost, $"Lost {Beside(lost, limit, 0)}{UnitText}", limit);
    }

    public override GoalStatus? Watched(CheckContext context)
    {
        var limit = ScaledLimit(context);
        return ReadingNow(context) is { } now && FirstReading(context) is { } first ? GradedBand.AtLeast(Field, first - limit, limit, now) : null;
    }
}

[SpecType("spread", "The field moves less than the limit between its lowest and highest reading. Without a unit it is a ratio, shown as percent.")]
public sealed record SpreadCheck : LimitCheck
{
    protected override CheckResult Measure(CheckContext context)
    {
        var values = Readings(context);
        var limit = ScaledLimit(context);
        var expected = Unit is null ? $"Moved under {limit * 100:0}%" : $"Moved under {Trimmed(limit)}{UnitText}";
        if (values.Count == 0) return NotReported(expected);

        var moved = values.Max() - values.Min();
        return Scored(expected, moved, Unit is null ? $"Moved {moved * 100:0.#}%" : $"Moved {Beside(moved, limit, 1)}{UnitText}", limit);
    }
}

[SpecType("maxRate", "The field changes no faster than the limit per second. With a gate field, only while the student is moving that control, so a gust isn't blamed on them.")]
public sealed record MaxRateCheck : LimitCheck
{
    private const double RateWindowSeconds = 1;
    private const double MinRateWindowSeconds = 0.5;

    public TelemetryField? GateField { get; init; }
    public double? GateRate { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var limit = ScaledLimit(context);
        var expected = $"Under {Trimmed(limit)}{UnitText}";
        return FastestChange(Samples(context)) is { } rate
            ? Scored(expected, rate, $"Fastest {Beside(rate, limit, 1)}{UnitText}", limit)
            : NotReported(expected);
    }

    private double? FastestChange(IReadOnlyList<TelemetrySample> samples)
    {
        double? fastest = null;
        var j = 0;
        for (var i = 0; i < samples.Count; i++)
        {
            while (j < samples.Count - 1 && samples[j].SimTimeS - samples[i].SimTimeS < RateWindowSeconds) j++;
            var dt = samples[j].SimTimeS - samples[i].SimTimeS;
            if (dt < MinRateWindowSeconds || Field.Read(samples[i]) is not { } from || Field.Read(samples[j]) is not { } to) continue;
            if (GateField is not null && GateField.Read(samples[i]) is { } gateFrom && GateField.Read(samples[j]) is { } gateTo && Math.Abs(gateTo - gateFrom) / dt < GateRate) continue;

            fastest = Math.Max(fastest ?? 0, Math.Abs(to - from) / dt);
        }

        return fastest ?? (samples.Any(s => Field.Read(s) is not null) ? 0 : null);
    }
}

[SpecType("overshoot", "The field goes no more than the limit past a target, on the side given by beyond (1 above, -1 below): a bank or an altitude overshot. With abs, either side of zero; with relativeTo, the target is a change since that step was completed.")]
public sealed record OvershootCheck : LimitCheck
{
    public required double Target { get; init; }

    /// <summary>1 when going past means above the target, -1 when below.</summary>
    public required int Beyond { get; init; }

    /// <summary>Judge the reading without its sign: a bank of 30° left or right.</summary>
    public bool Abs { get; init; }

    /// <summary>The target is this much away from the reading at the end of that step.</summary>
    public string? RelativeTo { get; init; }

    [JsonIgnore]
    public override IEnumerable<string> StepsReferenced => RelativeTo is null ? base.StepsReferenced : base.StepsReferenced.Append(RelativeTo);

    protected override CheckResult Measure(CheckContext context)
    {
        var values = Readings(context);
        var limit = ScaledLimit(context);
        var expected = $"No more than {Trimmed(limit)}{UnitText} past";
        if (values.Count == 0) return NotReported(expected);

        double from = 0;
        if (RelativeTo is not null)
        {
            if (AtEndOf(RelativeTo, context) is not { } reading) return Result(expected, "Not measured", CheckStatus.NotChecked, null);
            from = reading;
        }

        var target = from + Target;
        if (!Abs) context.Refs.Add(new ChartRefLine(Field.Name, target, $"Target {Whole(target)}"));
        var past = Math.Max(0, values.Max(v => ((Abs ? Math.Abs(v) : v) - target) * Beyond));
        return Scored(expected, past, $"{Beside(past, limit, 1)}{UnitText} past", limit);
    }

    public override GoalStatus? Watched(CheckContext context)
    {
        if (ReadingNow(context) is not { } now) return null;

        var from = RelativeTo is null ? 0 : AtEndOf(RelativeTo, context);
        if (from is not { } reading) return null;

        var (limit, target, value) = (ScaledLimit(context), reading + Target, Abs ? Math.Abs(now) : now);
        return Beyond > 0 ? GradedBand.AtMost(Field, target + limit, limit, value) : GradedBand.AtLeast(Field, target - limit, limit, value);
    }
}

/// <summary>How far apart two readings are, with headings measured the short way round.</summary>
internal static class Angles
{
    public static double Apart(double a, double b, bool angle)
    {
        var d = Math.Abs(a - b);
        if (!angle) return d;

        d %= 360;
        return d > 180 ? 360 - d : d;
    }

    /// <summary>The change from one heading to another the short way round, from -180° to 180°.</summary>
    public static double Turned(double from, double to) => ((to - from) % 360 + 540) % 360 - 180;
}
