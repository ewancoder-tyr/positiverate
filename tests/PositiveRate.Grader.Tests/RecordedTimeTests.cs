using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

public class RecordedTimeTests
{
    private sealed class Rec
    {
        public readonly List<TelemetrySample> S = [];
        private double _sim = 1000;
        private long _wall = 5_000_000;

        public Rec Add(double seconds, bool ground, double speed = 0, string? airport = "1O2", bool paused = false, double rate = 1, bool crashed = false)
        {
            for (var i = 0; i < seconds * 10; i++)
            {
                if (!paused) _sim += 0.1;
                _wall += 100;
                S.Add(new TelemetrySample { SimTimeS = _sim, WallTimeMs = _wall, OnGround = ground, GroundSpeedKt = speed, AirportIdent = airport, Paused = paused, SimRate = rate, Crashed = crashed });
            }

            return this;
        }
    }

    [Fact]
    public void A_recording_counts_from_its_beginning_to_its_end_standing_still_or_not()
    {
        var flown = RecordedTime.Of(new Rec().Add(120, true).Add(60, true, 15).Add(600, false, 100, airport: null).Add(60, true, 15, "KBDN").Add(120, true, 0, "KBDN").S)!;

        Assert.Equal(960, flown.Seconds, 0);
        Assert.Equal(600, flown.AirborneSeconds, 0);
        Assert.Equal(1, flown.Landings);
        Assert.Equal("1O2", flown.Departure);
        Assert.Equal("KBDN", flown.Arrival);
        Assert.False(flown.EndedInAir);
    }

    [Fact]
    public void A_lesson_on_the_ground_is_logged_too()
    {
        var flown = RecordedTime.Of(new Rec().Add(300, true).S)!;

        Assert.Equal(300, flown.Seconds, 0);
        Assert.Equal(0, flown.AirborneSeconds, 0);
        Assert.Equal(0, flown.Landings);
    }

    [Fact]
    public void Paused_and_accelerated_time_is_left_out()
    {
        var flown = RecordedTime.Of(new Rec().Add(100, false, 100).Add(50, false, 100, paused: true).Add(30, false, 100, rate: 4).Add(100, false, 100).S)!;

        Assert.Equal(200, flown.Seconds, 0);
        Assert.Equal(50, flown.PausedSeconds, 0);
        Assert.Equal(30, flown.AcceleratedSeconds, 0);
        Assert.True(flown.EndedInAir);
    }

    [Fact]
    public void Touch_and_goes_are_landings_and_a_crash_is_not()
    {
        var circuits = new Rec().Add(20, true, 40);
        for (var i = 0; i < 3; i++) circuits.Add(300, false, 90).Add(10, true, 50);
        Assert.Equal(3, RecordedTime.Of(circuits.S)!.Landings);

        Assert.Equal(0, RecordedTime.Of(new Rec().Add(60, false, 90).Add(2, true, 60).Add(5, true, 0, crashed: true).S)!.Landings);
    }

    [Fact]
    public void A_recording_without_telemetry_has_no_line()
    {
        Assert.Null(RecordedTime.Of([]));
    }
}
