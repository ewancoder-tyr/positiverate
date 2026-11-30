using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>A turn is read the way nearest the one asked for: a turn to downwind that goes a little past the reciprocal is still a left turn.</summary>
public class TurnedConditionTests
{
    private static readonly TelemetryField Heading = TelemetryField.Get("headingDegTrue");

    private static TelemetrySample At(double heading) => new() { SimTimeS = 0, HeadingDegTrue = heading };

    private static StepFrame From(double heading) => new(At(heading), new Dictionary<string, TelemetrySample>());

    [Theory]
    [InlineData(111, true, -189)] // Runway 28 to downwind, 9° past the reciprocal: once read as 171° right.
    [InlineData(130, true, -170)]
    [InlineData(150, false, -150)]
    [InlineData(90, false, -210)]
    public void A_left_turn_past_the_reciprocal_stays_left(double heading, bool holds, double shown)
    {
        var downwind = new TurnedCondition { Field = Heading, Value = -180, Tol = 25 };

        Assert.Equal(holds, downwind.Holds(At(heading), From(300)));
        Assert.Equal(shown, downwind.Progress(At(heading), From(300), null).Actual!.Value, 1);
    }

    [Theory]
    [InlineData(80, true, -10)]
    [InlineData(100, true, 10)]
    [InlineData(110, false, 20)]
    public void No_turn_reads_either_way(double heading, bool holds, double shown)
    {
        var straight = new TurnedCondition { Field = Heading, Value = 0, Tol = 15 };

        Assert.Equal(holds, straight.Holds(At(heading), From(90)));
        Assert.Equal(shown, straight.Progress(At(heading), From(90), null).Actual!.Value, 1);
    }
}
