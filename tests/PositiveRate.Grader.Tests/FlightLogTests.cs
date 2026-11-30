using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

public class FlightLogTests
{
    private sealed class Rec
    {
        public readonly List<TelemetrySample> S = [];
        public double T = 1000;

        public Rec Add(double seconds, bool ground, double speed, string? airport = "1O2", bool paused = false, double rate = 1, bool? engine = true)
        {
            var dt = paused ? 0.1 : 0.1;
            for (var i = 0; i < seconds * 10; i++)
            {
                T += dt;
                S.Add(new TelemetrySample { SimTimeS = T, WallTimeMs = (long)(T * 1000), OnGround = ground, GroundSpeedKt = speed, AirportIdent = airport, Paused = paused, SimRate = rate, EngineRunning = engine });
            }

            return this;
        }
    }

    [Fact]
    public void A_simple_flight_logs_time_and_one_landing()
    {
        var entries = FlightLogAnalyzer.Analyze(new Rec().Add(30, true, 0).Add(60, true, 15).Add(600, false, 100).Add(60, true, 15).Add(120, true, 0).S);

        var e = Assert.Single(entries);
        Assert.Equal(1, e.Landings);
        Assert.Equal(720, e.Seconds, 0);
        Assert.Equal(600, e.AirborneSeconds, 0);
        Assert.Equal("1O2", e.Departure);
    }

    [Fact]
    public void Touch_and_goes_stay_in_one_flight_and_count_as_landings()
    {
        var rec = new Rec().Add(20, true, 40);
        for (var i = 0; i < 3; i++) rec.Add(300, false, 90).Add(10, true, 50);

        var e = Assert.Single(FlightLogAnalyzer.Analyze(rec.S));
        Assert.Equal(3, e.Landings);
    }

    [Fact]
    public void Paused_and_accelerated_time_is_left_out()
    {
        var e = Assert.Single(FlightLogAnalyzer.Analyze(new Rec().Add(100, false, 100).Add(50, false, 100, paused: true).Add(30, false, 100, rate: 4).Add(100, false, 100).S));

        Assert.Equal(200, e.Seconds, 0);
        Assert.Equal(50, e.PausedSeconds, 0);
        Assert.Equal(30, e.AcceleratedSeconds, 0);
    }

    [Fact]
    public void A_pause_is_timed_by_the_wall_clock_because_the_sims_clock_stands_still()
    {
        var rec = new Rec().Add(100, false, 100);
        var frozen = rec.S[^1];
        for (var second = 1; second <= 40; second++) rec.S.Add(frozen with { Paused = true, WallTimeMs = frozen.WallTimeMs + second * 1000 });

        var e = Assert.Single(FlightLogAnalyzer.Analyze(rec.S));

        Assert.Equal(39, e.PausedSeconds, 0);
        Assert.Equal(100, e.Seconds, 0);
    }

    [Fact]
    public void A_crash_is_not_a_landing_and_ends_the_flight()
    {
        var rec = new Rec().Add(20, true, 40).Add(300, false, 90);
        // The ground comes first, and the sim calls it a crash a moment later. After that its readings freeze, still showing flying speed.
        var wreck = rec.S[^1] with { OnGround = true };
        for (var i = 1; i <= 600; i++) rec.S.Add(wreck with { SimTimeS = wreck.SimTimeS + i * 0.1, WallTimeMs = wreck.WallTimeMs + i * 100, Crashed = i > 5 });

        var e = Assert.Single(FlightLogAnalyzer.Analyze(rec.S));

        Assert.Equal(0, e.Landings);
        Assert.Equal(300, e.AirborneSeconds, 0);
        Assert.False(e.EndedInAir);
    }

    [Fact]
    public void A_long_stop_on_the_ground_ends_the_flight()
    {
        var entries = FlightLogAnalyzer.Analyze(new Rec().Add(100, false, 100).Add(5, true, 20).Add(90, true, 0).Add(10, true, 40).Add(100, false, 100).S);

        Assert.Equal(2, entries.Count);
    }

    [Fact]
    public void A_short_stop_is_part_of_the_flight()
    {
        var e = Assert.Single(FlightLogAnalyzer.Analyze(new Rec().Add(100, false, 100).Add(5, true, 20).Add(30, true, 0).Add(10, true, 40).Add(100, false, 100).S));

        Assert.Equal(245, e.Seconds, 0);
    }

    [Fact]
    public void Sim_time_going_backwards_starts_a_new_flight()
    {
        var rec = new Rec().Add(100, false, 100);
        rec.T = 50;
        rec.Add(100, false, 100);

        Assert.Equal(2, FlightLogAnalyzer.Analyze(rec.S).Count);
    }

    [Fact]
    public void Taxiing_alone_is_not_a_flight()
    {
        Assert.Empty(FlightLogAnalyzer.Analyze(new Rec().Add(200, true, 10).S));
    }

    [Fact]
    public void A_flight_cut_off_in_the_air_is_marked()
    {
        Assert.True(Assert.Single(FlightLogAnalyzer.Analyze(new Rec().Add(100, false, 100).S)).EndedInAir);
    }
}
