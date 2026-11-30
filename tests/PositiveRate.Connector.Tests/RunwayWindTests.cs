using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Connector.Tests;

/// <summary>What the connector works out about the aircraft and the wind from the direction of the runway in use.</summary>
public class RunwayWindTests
{
    private const double KnotsToMps = 0.514444;

    /// <summary>On runway 36 (true north), with a wind from the given true direction. X-Plane's wind vector points where the air goes: X east, Z south.</summary>
    private static TelemetrySample Sample(double windFromDeg, double windKt, double heading = 0, double track = 0, double groundSpeedKt = 60) => new()
    {
        HeadingDegTrue = heading, TrackDegTrue = track, GroundSpeedKt = groundSpeedKt, BankDeg = -4, YokeRollRatio = -0.5, LeftGearOnGround = true, RightGearOnGround = false,
        WindVectorXMs = -windKt * KnotsToMps * Math.Sin(double.DegreesToRadians(windFromDeg)),
        WindVectorZMs = windKt * KnotsToMps * Math.Cos(double.DegreesToRadians(windFromDeg)),
    };

    [Fact]
    public void A_wind_from_the_left_is_a_negative_crosswind_and_what_leans_left_leans_into_it()
    {
        var seen = RunwayWind.Apply(Sample(windFromDeg: 270, windKt: 15), runwayHeadingTrue: 0);

        Assert.Equal(-15, seen.CrosswindKt!.Value, 3);
        Assert.Equal(0, seen.HeadwindKt!.Value, 3);
        // Banked and rolled to the left, into the wind, with the left wheel down: the upwind one.
        Assert.Equal(4, seen.BankIntoWindDeg!.Value, 3);
        Assert.Equal(0.5, seen.RollIntoWindRatio!.Value, 3);
        Assert.False(seen.DownwindGearOnGround);
    }

    [Fact]
    public void The_same_attitude_in_a_wind_from_the_right_leans_away_from_it()
    {
        var seen = RunwayWind.Apply(Sample(windFromDeg: 90, windKt: 15), runwayHeadingTrue: 0);

        Assert.Equal(15, seen.CrosswindKt!.Value, 3);
        Assert.Equal(-4, seen.BankIntoWindDeg!.Value, 3);
        Assert.Equal(-0.5, seen.RollIntoWindRatio!.Value, 3);
        Assert.True(seen.DownwindGearOnGround);
    }

    [Fact]
    public void A_wind_at_an_angle_is_split_into_what_is_across_and_what_is_along()
    {
        // 20 kts from 30° right of a runway heading 090: half of it across, from the right.
        var seen = RunwayWind.Apply(Sample(windFromDeg: 120, windKt: 20), runwayHeadingTrue: 90);

        Assert.Equal(10, seen.CrosswindKt!.Value, 2);
        Assert.Equal(17.32, seen.HeadwindKt!.Value, 2);
    }

    [Fact]
    public void A_crab_and_a_drift_are_measured_from_the_runways_direction_also_through_north()
    {
        // Runway 01 (010°): the nose 8° left of it at 002°, the track 5° right of it at 015°.
        var seen = RunwayWind.Apply(Sample(0, 0, heading: 2, track: 15, groundSpeedKt: 60), runwayHeadingTrue: 10);
        Assert.Equal(-8, seen.RunwayHeadingOffDeg!.Value, 3);
        Assert.Equal(60 * Math.Sin(double.DegreesToRadians(5)), seen.RunwayDriftKt!.Value, 3);

        Assert.Equal(-8, RunwayWind.Apply(Sample(0, 0, heading: 357), runwayHeadingTrue: 5).RunwayHeadingOffDeg!.Value, 3);
    }

    [Fact]
    public void A_crosswind_too_light_to_have_a_side_gives_nothing_to_judge_toward_it()
    {
        var seen = RunwayWind.Apply(Sample(windFromDeg: 270, windKt: 1), runwayHeadingTrue: 0);

        Assert.Equal(-1, seen.CrosswindKt!.Value, 3);
        Assert.Null(seen.BankIntoWindDeg);
        Assert.Null(seen.RollIntoWindRatio);
        Assert.Null(seen.DownwindGearOnGround);
        // The crab and the drift need no wind.
        Assert.NotNull(seen.RunwayHeadingOffDeg);
    }

    [Fact]
    public void An_aircraft_that_reports_no_wind_gets_none()
    {
        var seen = RunwayWind.Apply(new TelemetrySample { HeadingDegTrue = 3 }, runwayHeadingTrue: 0);

        Assert.Null(seen.CrosswindKt);
        Assert.Null(seen.BankIntoWindDeg);
        Assert.Equal(3, seen.RunwayHeadingOffDeg);
        Assert.Null(seen.RunwayDriftKt);
    }

    [Fact]
    public void A_wind_set_across_a_runway_is_remembered_for_placing_the_aircraft_and_the_runway_in_use_is_the_one_ahead()
    {
        var tracker = new RunwayTracker(new AirportDatabase(null));
        Assert.Null(tracker.InUse);
        Assert.Null(tracker.WindAcross);

        var end = new RunwayEnd("09", 10, 20, 90, 1500);
        var airport = new Airport("TEST", "Test", 100, 10, 20, [end, new RunwayEnd("27", 10, 20.0137, 270, 1500)]);
        tracker.Lock(airport, end);
        tracker.Update(0, 10, 19.99, 600, 92, onGround: false, groundSpeedKt: 70);

        Assert.Equal((airport, end), tracker.InUse);
        tracker.WindAcross = tracker.InUse;
        Assert.Equal("09", tracker.WindAcross!.Value.End.Name);
    }
}
