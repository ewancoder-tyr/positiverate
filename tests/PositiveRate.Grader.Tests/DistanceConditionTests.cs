using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>Navigation steps are judged by distance over the ground from an earlier moment of the flight.</summary>
public class DistanceConditionTests
{
    private static readonly TelemetryField Latitude = TelemetryField.Get("latitudeDeg");

    private static TelemetrySample At(double latitude, double longitude = -100) => new() { SimTimeS = 0, LatitudeDeg = latitude, LongitudeDeg = longitude };

    private static StepFrame From(TelemetrySample start, TelemetrySample? departed = null) =>
        new(start, departed is null ? new Dictionary<string, TelemetrySample>() : new Dictionary<string, TelemetrySample> { ["airborne"] = departed });

    [Theory]
    [InlineData(40.1, false)] // 6 NM north: a degree of latitude is 60 NM.
    [InlineData(40.2, true)]  // 12 NM north.
    public void Traveled_is_measured_from_where_the_step_began(double latitude, bool expected)
    {
        var condition = new TraveledCondition { Field = Latitude, Value = 10 };

        Assert.Equal(expected, condition.Holds(At(latitude), From(At(40))));
    }

    [Fact]
    public void Distance_can_be_measured_from_the_end_of_an_earlier_step()
    {
        var out25 = new TraveledCondition { Field = Latitude, Value = 25, Other = "airborne" };
        var home = new BackWithinCondition { Field = Latitude, Value = 2, Other = "airborne" };
        var frame = From(At(40.5), departed: At(40));

        Assert.True(out25.Holds(At(40.5), frame));
        Assert.False(home.Holds(At(40.5), frame));
        Assert.True(home.Holds(At(40.02), frame));
        Assert.Equal(30, out25.Progress(At(40.5), frame, null).Actual!.Value, 1);
    }

    [Fact]
    public void Distance_east_and_west_shrinks_with_latitude()
    {
        var condition = new TraveledCondition { Field = Latitude, Value = 40 };

        // One degree of longitude at 60° north is 30 NM, not 60.
        Assert.False(condition.Holds(At(60, -99), From(At(60, -100))));
        Assert.True(condition.Holds(At(0, -99), From(At(0, -100))));
    }

    [Fact]
    public void An_unknown_position_never_strands_the_student()
    {
        var condition = new TraveledCondition { Field = Latitude, Value = 10 };

        Assert.True(condition.Holds(new TelemetrySample { SimTimeS = 0, LatitudeDeg = 40 }, From(At(40))));
    }
}
