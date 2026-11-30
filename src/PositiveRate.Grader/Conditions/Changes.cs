using System.Text.Json.Serialization;
using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>A condition on how far the field has moved since the step was called for.</summary>
public abstract record ChangeCondition : ConditionSpec
{
    protected double Start(double value, StepFrame frame) => Field.Read(frame.StepStart) ?? value;

    protected override double? Shown(double value, StepFrame frame) =>
        Field.Read(frame.StepStart) is { } start ? value - start : value;
}

[SpecType("rise", "The field has risen by at least the value since the step began.")]
public sealed record RiseCondition : ChangeCondition
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => value - Start(value, frame) >= Value;
}

[SpecType("drop", "The field has dropped by at least the value since the step began.")]
public sealed record DropCondition : ChangeCondition
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Start(value, frame) - value >= Value;
}

[SpecType("within", "The field is within the value of where it was when the step began.")]
public sealed record WithinCondition : ChangeCondition
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Math.Abs(value - Start(value, frame)) <= Value;
}

[SpecType("lost<=", "The field is no more than the value below where it was when the step began: altitude lost in a recovery.")]
public sealed record LostAtMostCondition : ChangeCondition
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Start(value, frame) - value <= Value;
}

[SpecType("turned", "The heading has changed by the value in degrees (negative is left), within the tolerance, since the step began or since the step named in 'other' ended.")]
public sealed record TurnedCondition : ConditionSpec
{
    private const double DefaultTolerance = 10;

    public double? Tol { get; init; }

    /// <summary>The step whose end the turn is measured from. Left out, the turn is measured from this step's start.</summary>
    public string? Other { get; init; }

    [JsonIgnore]
    public override double? Tolerance => Tol;

    [JsonIgnore]
    public override IEnumerable<string> StepsReferenced => Other is null ? [] : [Other];

    private TelemetrySample Reference(StepFrame frame) =>
        Other is not null && frame.StepEnds.TryGetValue(Other, out var end) ? end : frame.StepStart;

    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) =>
        Field.Read(Reference(frame)) is not { } from || Math.Abs(Turn(value, from) - Value) <= (Tol ?? DefaultTolerance);

    protected override double? Shown(double value, StepFrame frame) =>
        Field.Read(Reference(frame)) is { } from ? Turn(value, from) : value;

    /// <summary>
    /// The turn from the reference heading, read the way nearest the one asked for: 189° left on a 180° left turn, never 171° right.
    /// A heading alone cannot tell the two apart, and a turn to downwind often goes a little past the reciprocal.
    /// </summary>
    private double Turn(double heading, double from) => Value + SignedAngle(heading - from - Value);
}

[SpecType("changed", "The field has changed by the value, within the tolerance, since the step began or since the step named in 'other' ended: 400 ft above where the climb began.")]
public sealed record ChangedCondition : ConditionSpec
{
    public required double Tol { get; init; }

    /// <summary>The step whose end the change is measured from. Left out, it is measured from this step's start.</summary>
    public string? Other { get; init; }

    [JsonIgnore]
    public override double? Tolerance => Tol;

    [JsonIgnore]
    public override IEnumerable<string> StepsReferenced => Other is null ? [] : [Other];

    private TelemetrySample Reference(StepFrame frame) =>
        Other is not null && frame.StepEnds.TryGetValue(Other, out var end) ? end : frame.StepStart;

    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) =>
        Field.Read(Reference(frame)) is not { } from || Math.Abs(value - from - Value) <= Tol;

    protected override double? Shown(double value, StepFrame frame) =>
        Field.Read(Reference(frame)) is { } from ? value - from : value;
}

[SpecType("steady", "The field stays within the value of where it was when the step's other conditions began to hold. If it wanders, the hold time starts again.")]
public sealed record SteadyCondition : ConditionSpec
{
    /// <summary>Judged against the start of the held stretch by the step itself, so it never blocks the other conditions.</summary>
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => true;

    public bool IsSteady(TelemetrySample sample, TelemetrySample heldFrom) =>
        Field.Read(sample) is not { } value || Field.Read(heldFrom) is not { } anchor || Math.Abs(value - anchor) <= Value;

    public override GoalStatus Progress(TelemetrySample latest, StepFrame frame, TelemetrySample? heldFrom)
    {
        var moved = Field.Read(latest) is { } value && heldFrom is not null && Field.Read(heldFrom) is { } anchor ? Math.Abs(value - anchor) : (double?)null;
        return new GoalStatus(Field.Name, Op, Value, Tolerance, moved, heldFrom is not null && IsSteady(latest, heldFrom));
    }
}

[SpecType("past45", "The aircraft is at or behind the 45° line from the runway threshold: as far behind it as it is out to the side, times the value.")]
public sealed record Past45Condition : ConditionSpec
{
    /// <summary>The field that gives the distance out to the side of the runway.</summary>
    public TelemetryField? Other { get; init; }

    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) =>
        Other?.Read(sample) is not { } side || value <= -Math.Abs(side) * Value;
}
