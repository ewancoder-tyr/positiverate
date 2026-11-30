using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>Readings from just before a task began, to measure change against.</summary>
public sealed class Reference(IReadOnlyList<TelemetrySample> window, TelemetryField anchorField, double anchor)
{
    /// <summary>Null when the aircraft doesn't report the field.</summary>
    public double? Mean(TelemetryField field)
    {
        if (field == anchorField) return anchor;

        var values = window.Select(field.Read).Where(v => v is not null).Select(v => v!.Value).ToList();
        return values.Count == 0 ? null : values.Average();
    }
}

/// <summary>Everything a check may look at: the samples of one task as flown, and where it writes chart annotations.</summary>
public sealed class CheckContext
{
    public required IReadOnlyList<TelemetrySample> Whole { get; init; }

    /// <summary>The task with the level flight just before it, for checks that compare the timing of two fields.</summary>
    public required IReadOnlyList<TelemetrySample> WithLeadIn { get; init; }

    /// <summary>The stretch where the maneuver was established.</summary>
    public required IReadOnlyList<TelemetrySample> Established { get; init; }

    public required Reference Reference { get; init; }
    public required Strictness Strictness { get; init; }

    public required TelemetrySample Began { get; init; }

    public required bool Finished { get; init; }

    /// <summary>1 or -1: the direction of the maneuver, for targets written without a sign.</summary>
    public int Sign { get; init; } = 1;

    /// <summary>The chart label for the moment the task began.</summary>
    public string BeganLabel { get; init; } = "";

    /// <summary>The sample at which each step was completed, by step id.</summary>
    public IReadOnlyDictionary<string, TelemetrySample>? StepEnds { get; init; }

    /// <summary>The held stretch of each measured step, by step id.</summary>
    public IReadOnlyDictionary<string, List<TelemetrySample>>? StepSamples { get; init; }

    /// <summary>The sample being flown right now, when the task is looked at live (<see cref="CheckSpec.Watched"/>).</summary>
    public TelemetrySample? Latest { get; init; }

    /// <summary>The step whose hold is running right now, when it is a held step: one long enough for a word of correction to be of use.</summary>
    public string? HeldStep { get; init; }

    public List<ChartRefLine> Refs { get; } = [];
    public List<ChartMarkLine> Marks { get; } = [];
    public List<string> Milestones { get; } = [];
}
