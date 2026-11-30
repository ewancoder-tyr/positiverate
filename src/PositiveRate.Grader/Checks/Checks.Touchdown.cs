using System.Globalization;

namespace PositiveRate.Grader;

/// <summary>
/// The load factor a touchdown at the sink rate read would put on the gear, estimated, never graded: the sim's load factor at the moment
/// of contact is a spike that a sample catches at any point, so the sink rate is what is graded, and this shows what it means in G.
/// A spring gear's peak load grows about in step with the sink rate, so the estimate is a straight line through 1 G at no sink and the gear's
/// design point (designSinkFpm at designLoad).
/// </summary>
[SpecType("sinkLoad", "The load factor a touchdown at the sink rate read would give, estimated from the gear's design point (designSinkFpm at designLoad). Shown, never graded.")]
public sealed record SinkLoadCheck : FieldCheck
{
    public required double DesignSinkFpm { get; init; }

    public required double DesignLoad { get; init; }

    protected override CheckResult Measure(CheckContext context)
    {
        const string expected = "Estimated from the sink rate";
        var values = Readings(context);
        if (values.Count == 0) return NotReported(expected);

        var load = Estimate(values.Max(Math.Abs));
        return Result(expected, $"About {load.ToString("0.0", CultureInfo.InvariantCulture)} G", CheckStatus.NotChecked, null);
    }

    public double Estimate(double sinkFpm) => 1 + sinkFpm / DesignSinkFpm * (DesignLoad - 1);
}
