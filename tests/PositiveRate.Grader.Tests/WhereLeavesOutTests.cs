using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// A check limited by where to part of the flight (the mixture full rich at touchdown, only at a field below 6,000 ft)
/// is graded where it applies, and reads "does not apply here" elsewhere, never as a field the aircraft doesn't report.
/// </summary>
public class WhereLeavesOutTests
{
    private static readonly RangeCheck MixtureRich = new()
    {
        Id = "mixture-rich",
        Label = "Mixture full rich at touchdown",
        Field = TelemetryField.Get("mixtureRatio"),
        Min = 0.9,
        Max = 1,
        Percent = true,
        FromStep = "far",
        Step = "down",
        Where =
        [
            new AtLeastCondition { Field = TelemetryField.Get("onGround"), Value = 1 },
            new AtMostCondition { Field = TelemetryField.Get("altitudeFtMsl"), Value = 6000 },
        ],
        First = true,
    };

    [Theory]
    [InlineData(1500, 1.0, CheckStatus.Pass)]
    [InlineData(1500, 0.7, CheckStatus.Fail)]
    [InlineData(9900, 0.7, CheckStatus.NotChecked)]
    public void The_mixture_is_graded_at_touchdown_only_below_the_elevation(double fieldFt, double mixture, CheckStatus expected)
    {
        var result = MixtureRich.Evaluate(Landing(fieldFt, mixture, landed: true));

        Assert.Equal(expected, result.Status);
        if (expected == CheckStatus.NotChecked) Assert.Equal("Does not apply here", result.Actual);
    }

    [Fact]
    public void Before_the_landing_the_check_is_not_said_to_be_left_out()
    {
        var result = MixtureRich.Evaluate(Landing(9900, 0.7, landed: false));

        Assert.NotEqual("Does not apply here", result.Actual);
    }

    /// <summary>A final approach to a field at the given elevation, then the touchdown with the mixture where it was set, unless still flying.</summary>
    private static CheckContext Landing(double fieldFt, double mixture, bool landed)
    {
        var samples = Enumerable.Range(0, 10)
            .Select(i => new TelemetrySample
            {
                SimTimeS = i,
                OnGround = landed && i >= 6,
                AltitudeFtMsl = fieldFt + Math.Max(0, 300 - 50 * i),
                MixtureRatio = mixture,
            })
            .ToList();
        var ends = new Dictionary<string, TelemetrySample> { ["far"] = samples[0] };
        if (landed) ends["down"] = samples[^1];

        return new CheckContext
        {
            Whole = samples,
            WithLeadIn = samples,
            Established = samples,
            Reference = new Reference([samples[0]], TelemetryField.Get("altitudeFtMsl"), fieldFt),
            Strictness = Strictness.Standard,
            Began = samples[0],
            Finished = landed,
            StepEnds = ends,
        };
    }
}
