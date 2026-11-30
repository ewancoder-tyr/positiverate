using System.Text.Json.Serialization;
using PositiveRate.Protocol;

namespace PositiveRate.Grader;

[SpecType(">=", "The field is at least the value.")]
public sealed record AtLeastCondition : ConditionSpec
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => value >= Value;
}

[SpecType("<=", "The field is at most the value.")]
public sealed record AtMostCondition : ConditionSpec
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => value <= Value;
}

[SpecType("abs>=", "The field is at least the value, either side of zero.")]
public sealed record MagnitudeAtLeastCondition : ConditionSpec
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Math.Abs(value) >= Value;
}

[SpecType("abs<=", "The field is within the value of zero.")]
public sealed record MagnitudeAtMostCondition : ConditionSpec
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Math.Abs(value) <= Value;
}

[SpecType("near", "The field is within the tolerance of the value.")]
public sealed record NearCondition : ConditionSpec
{
    public required double Tol { get; init; }

    [JsonIgnore]
    public override double? Tolerance => Tol;

    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Math.Abs(value - Value) <= Tol;
}

[SpecType("absnear", "The field is within the tolerance of the value, either side of zero: a bank of 30° left or right.")]
public sealed record MagnitudeNearCondition : ConditionSpec
{
    public required double Tol { get; init; }

    [JsonIgnore]
    public override double? Tolerance => Tol;

    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Math.Abs(Math.Abs(value) - Value) <= Tol;
}

[SpecType("apart<=", "The field and the one named in 'pair' are within the value of each other: two toe brakes pressed evenly.")]
public sealed record ApartAtMostCondition : ConditionSpec
{
    public required TelemetryField Pair { get; init; }

    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Pair.Read(sample) is not { } other || Math.Abs(value - other) <= Value;

    /// <summary>The reading shown is how far apart the two are.</summary>
    public override GoalStatus Progress(TelemetrySample latest, StepFrame frame, TelemetrySample? heldFrom) =>
        new(Field.Name, Op, Value, Tolerance, Field.Read(latest) - Pair.Read(latest) is { } apart ? Math.Abs(apart) : null, Holds(latest, frame));
}
