using System.Text.Json.Serialization;
using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>What a condition is judged against, besides the sample itself.</summary>
/// <param name="StepStart">The sample at which the step was called for.</param>
/// <param name="StepEnds">The sample at which each earlier step of the task was completed, by step id.</param>
public readonly record struct StepFrame(TelemetrySample StepStart, IReadOnlyDictionary<string, TelemetrySample> StepEnds);

/// <summary>
/// One thing that must be true of a telemetry field for a step to be done.
/// Add a kind by deriving from this and naming it with <see cref="SpecTypeAttribute"/>.
/// </summary>
public abstract record ConditionSpec
{
    public required TelemetryField Field { get; init; }
    public required double Value { get; init; }

    /// <summary>The name exercises use for this kind of condition.</summary>
    [JsonIgnore]
    public string Op => SpecTypes.NameOf(GetType());

    [JsonIgnore]
    public virtual double? Tolerance => null;

    [JsonIgnore]
    public virtual IEnumerable<string> StepsReferenced => [];

    /// <summary>A field the aircraft can't report must never strand the student on a step, so an unknown value counts as met.</summary>
    public bool Holds(TelemetrySample sample, StepFrame frame) =>
        Field.Read(sample) is not { } value || Test(value, sample, frame);

    protected abstract bool Test(double value, TelemetrySample sample, StepFrame frame);

    /// <summary>The number shown beside this condition's target: the reading, or its change, depending on the kind.</summary>
    protected virtual double? Shown(double value, StepFrame frame) => value;

    /// <param name="heldFrom">The sample at which the step's conditions began to hold, if they hold now.</param>
    public virtual GoalStatus Progress(TelemetrySample latest, StepFrame frame, TelemetrySample? heldFrom)
    {
        var shown = Field.Read(latest) is { } value ? Shown(value, frame) : null;
        return new GoalStatus(Field.Name, Op, Value, Tolerance, shown, Holds(latest, frame));
    }

    /// <summary>An angle change folded into -180 to 180, so a turn through north reads correctly.</summary>
    protected static double SignedAngle(double degrees) => ((degrees % 360) + 540) % 360 - 180;
}
