using System.Text.Json.Serialization;
using PositiveRate.Protocol;

namespace PositiveRate.Grader;

[SpecType("range", "Every reading of the field is between min and max. Without a max, every reading is at least min.")]
public sealed record RangeCheck : FieldCheck
{
    public required double Min { get; init; }
    public double? Max { get; init; }

    /// <summary>The field is a ratio, written as percent: a pedal held full.</summary>
    public bool Percent { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        var values = Readings(context);
        var expected = Max is { } top ? $"{Shown(Min)} to {Shown(top)}{Units}" : $"At least {Shown(Min)}{Units}";
        if (values.Count == 0) return LeftOut(context) ? DoesNotApply(expected) : NotReported(expected);

        return PassOrFail(expected, $"{Reading(values.Min(), Min)} to {Reading(values.Max(), Max ?? Min)}{Units}", values.Min() >= Min && (Max is null || values.Max() <= Max));
    }

    private string Shown(double value) => Percent ? Whole(value * 100) : Trimmed(value);

    private string Reading(double value, double bound) => Percent ? Beside(value * 100, bound * 100, 0) : Beside(value, bound, 0);

    private string Units => Percent ? "%" : UnitText;

    public override GoalStatus? Watched(CheckContext context)
    {
        if (ReadingNow(context) is not { } now) return null;
        if (Max is not { } top) return GradedBand.AtLeast(Field, Min, null, now);

        // A range written from zero is a ceiling: nothing is asked to stay above nothing.
        return Min == 0 && top > 0 ? GradedBand.AtMost(Field, top, null, now) : GradedBand.Around(Field, (Min + top) / 2, (top - Min) / 2, now);
    }
}

[SpecType("atStep", "The field is between min and max at the moment a step is completed. With fromStep, its change since that earlier step was completed.")]
public sealed record AtStepCheck : CheckSpec
{
    public required TelemetryField Field { get; init; }
    public string? Unit { get; init; }
    public required string Step { get; init; }
    public required double Min { get; init; }
    public required double Max { get; init; }

    /// <summary>Judge the reading without its sign: distance either side of the centerline.</summary>
    public bool Abs { get; init; }

    /// <summary>Measure the change since this step ended: "levelled off 1,000 ft below where the descent began".</summary>
    public string? FromStep { get; init; }

    /// <summary>The field is a heading, so the change since FromStep is taken the short way round: 355° to 5° is 10°.</summary>
    public bool Angle { get; init; }

    [JsonIgnore]
    public override IEnumerable<string> StepsReferenced => FromStep is null ? [Step] : [Step, FromStep];

    protected override CheckResult Measure(CheckContext context)
    {
        var unit = Unit ?? "";
        var expected = $"{Trimmed(Min)} to {Trimmed(Max)}{unit}";
        var notMeasured = Result(expected, "Not measured", CheckStatus.NotChecked, null);
        if (context.StepEnds is null || !context.StepEnds.TryGetValue(Step, out var at) || Field.Read(at) is not { } reading) return notMeasured;

        if (FromStep is not null)
        {
            if (!context.StepEnds.TryGetValue(FromStep, out var before) || Field.Read(before) is not { } start) return notMeasured;
            reading = Angle ? Angles.Turned(start, reading) : reading - start;
        }

        var value = Abs ? Math.Abs(reading) : reading;
        return PassOrFail(expected, $"{Beside(value, Min, Max, 0)}{unit}", value >= Min && value <= Max);
    }

    /// <summary>
    /// Only while the step it is read at is being held: the reading at the end of a hold is the reading of the hold.
    /// At an event (a lift-off, a touchdown) the reading is still on its way there, and a cue would call a normal acceleration a miss.
    /// </summary>
    public override GoalStatus? Watched(CheckContext context)
    {
        if (FromStep is not null || context.HeldStep != Step || context.Latest is not { } latest || Field.Read(latest) is not { } now) return null;

        return Abs && Min <= 0 ? GradedBand.WithinOfZero(Field, Max, now)
            : Min == 0 && Max > 0 ? GradedBand.AtMost(Field, Max, null, now)
            : GradedBand.Around(Field, (Min + Max) / 2, (Max - Min) / 2, Abs ? Math.Abs(now) : now);
    }
}

[SpecType("change", "The field moves at least the target away from its level-flight value, in the direction of sign.")]
public sealed record ChangeCheck : FieldCheck
{
    public required double Target { get; init; }
    public int Sign { get; init; } = 1;

    protected override CheckResult Measure(CheckContext context)
    {
        var values = Readings(context);
        var expected = $"At least {Whole(Target)}{UnitText}";
        if (values.Count == 0 || context.Reference.Mean(Field) is not { } level) return NotReported(expected);

        context.Refs.Add(new ChartRefLine(Field.Name, level, $"Start {Whole(level)}"));
        context.Refs.Add(new ChartRefLine(Field.Name, level + Sign * Target, $"Target {Whole(level + Sign * Target)}"));
        var change = Math.Max(0, values.Max(v => (v - level) * Sign));
        if (change >= Target) context.Milestones.Add("target");
        return Result(expected, $"{Beside(change, Target, 1)}{UnitText}", change >= Target ? CheckStatus.Pass : CheckStatus.Fail, Closeness(Target, Math.Max(change, 0.001)));
    }
}

[SpecType("leads", "The field starts to move only after the maneuver began: airspeed follows pitch, not the other way round.")]
public sealed record LeadsCheck : CheckSpec
{
    private const string Expected = "Follows the input";

    public required TelemetryField Field { get; init; }
    public int Sign { get; init; } = 1;

    /// <summary>How far the field must move from its level-flight value to count as moving.</summary>
    public required double MoveDelta { get; init; }
    public string? MovedLabel { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        if (context.Reference.Mean(Field) is not { } level) return NotReported(Expected);

        var moved = context.WithLeadIn.Skip(1).FirstOrDefault(s => Field.Read(s) is { } v && (v - level) * Sign >= MoveDelta);
        if (moved is null) return Result(Expected, "Never moved the expected way", CheckStatus.Fail, 0);

        context.Marks.Add(new ChartMarkLine(Field.Name, context.Began.SimTimeS, context.BeganLabel));
        context.Marks.Add(new ChartMarkLine(Field.Name, moved.SimTimeS, MovedLabel ?? "Moved"));
        var lag = moved.SimTimeS - context.Began.SimTimeS;
        return PassOrFail(Expected, lag > 0 ? $"Followed {OneDecimal(lag)} s after" : $"Moved {OneDecimal(-lag)} s before", lag > 0);
    }
}
