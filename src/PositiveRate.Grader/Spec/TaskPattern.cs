using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>How a task is found in the telemetry. Add a kind by deriving from this and naming it with <see cref="SpecTypeAttribute"/>.</summary>
public abstract record TaskPattern;

[SpecType("sequence", "Ordered steps, each done when its conditions have held for a time.")]
public sealed record SequencePattern : TaskPattern
{
    public required IReadOnlyList<StepSpec> Steps { get; init; }
}
