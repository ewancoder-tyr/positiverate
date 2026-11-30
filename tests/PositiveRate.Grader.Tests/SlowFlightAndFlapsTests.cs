using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// The parts written for Navigraph's lesson 6 (slow flight with the flaps up, the lift of the flaps, slow flight with the flaps down),
/// flown by a made-up aircraft that does exactly what each step asks: each part must be passable as written, and fail on what it grades.
/// </summary>
public class SlowFlightAndFlapsTests
{
    /// <summary>A flight put together from stretches, each a steady state held for some seconds.</summary>
    private sealed class Flight
    {
        public List<TelemetrySample> Samples { get; } = [];
        private double _t = 100;
        private double _altitude = 6000;

        public Flight Fly(double seconds, double ias, double vs = 0, double bank = 0, double throttle = 0.5, double rpm = 1800, double flaps = 0, double pitch = 6)
        {
            for (var i = 0; i < (int)(seconds * 10); i++)
            {
                _t += 0.1;
                _altitude += vs / 600;
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, PitchDeg = pitch, BankDeg = bank, VerticalSpeedFpm = vs, AirspeedKt = ias, AltitudeFtMsl = _altitude, HeadingDegTrue = 90,
                    ThrottleRatio = throttle, EngineRpm = rpm, SlipDeg = 0, FlapRatio = flaps, StallWarning = false, LoadFactorG = 1, OnGround = false, Paused = false, SimRate = 1,
                });
            }
            return this;
        }

        public Flight Level() => Fly(17, 100, throttle: 0.7, rpm: 2300, pitch: 2);
        public Flight Slow(double seconds = 6, double flaps = 0) => Fly(seconds, 65, flaps: flaps, rpm: flaps > 0 ? 2100 : 1800);

        /// <summary>The part's opening: slow flight held for its ten seconds, then the pause before the first call.</summary>
        public Flight Opening(double flaps = 0) => Slow(16, flaps);

        /// <summary>The time to look, then the turn held, then wings level.</summary>
        public Flight Turn(double bank, double flaps = 0) => Slow(6, flaps).Slow(7, flaps).Fly(21, 65, bank: bank, flaps: flaps).Slow(4, flaps);
    }

    private static GradeResult Grade(string exercise, string part, Flight flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Part(exercise, part), Strictness.Standard);

    private static string Why(GradeResult grade) => string.Join("; ",
        grade.Tasks.Where(t => t.Current is not null).Select(t => $"{t.TaskId} waits at {t.Current!.StepId}")
            .Concat(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status == CheckStatus.Fail).Select(c => $"{c.Id}: {c.Actual}")));

    private static CheckStatus Check(GradeResult grade, string id) => grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == id).Status;

    /// <summary>Power off, the nose raised as the airspeed falls, power back in near 65 kts, then the 20 seconds held.</summary>
    private static Flight Entry(double sinkWhileSlowing) => new Flight().Level()
        .Fly(2, 92, sinkWhileSlowing, rpm: 1500, pitch: 3)
        .Fly(20, 69, sinkWhileSlowing, rpm: 1500, pitch: 6)
        .Slow().Slow(21);

    [Fact]
    public void Slow_flight_is_entered_and_held_with_the_altitude_kept()
    {
        var grade = Grade("slow-flight", "entry", Entry(0));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_entry_fails_when_height_is_lost_while_slowing_down()
    {
        var grade = Grade("slow-flight", "entry", Entry(-600));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "altitude"));
    }

    [Theory]
    [InlineData("slow-flight", 0)]
    [InlineData("slow-flight-flaps", 1)]
    public void Turns_at_fifteen_degrees_pass_left_and_then_right(string exercise, double flaps)
    {
        var grade = Grade(exercise, "turns", new Flight().Opening(flaps).Turn(-15, flaps).Turn(15, flaps));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_turn_to_the_wrong_side_is_not_taken_for_the_one_called()
    {
        var grade = Grade("slow-flight", "turns", new Flight().Opening().Turn(-15).Turn(-15));

        Assert.Equal("turn", grade.Tasks[^1].Current!.StepId);
    }

    [Fact]
    public void A_turn_with_the_flaps_up_does_not_count_as_one_with_flaps()
    {
        var grade = Grade("slow-flight-flaps", "turns", new Flight().Opening().Turn(-15).Turn(15));

        Assert.Equal("dirty", grade.Tasks[0].Current!.StepId);
    }

    /// <summary>One airspeed while descending, level, climbing, and level again.</summary>
    private static Flight ThreePaths(double climbSpeed) => new Flight().Opening()
        .Fly(9, 65, -350, rpm: 1600, pitch: 5)
        .Slow(9)
        .Fly(9, climbSpeed, 300, throttle: 0.8, rpm: 2200, pitch: 8)
        .Slow(9);

    [Fact]
    public void One_airspeed_is_kept_on_three_flight_paths()
    {
        var grade = Grade("slow-flight", "pitch-power", ThreePaths(65));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_three_flight_paths_fail_when_the_airspeed_follows_the_power()
    {
        var grade = Grade("slow-flight", "pitch-power", ThreePaths(74));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "speed"));
    }

    /// <summary>Full power from slow flight, the airspeed built with the altitude held or not, then cruise power.</summary>
    private static Flight CleanRecovery(double climbWhileAccelerating) => new Flight().Opening()
        .Fly(2, 68, climbWhileAccelerating, throttle: 1, rpm: 2400, pitch: 5)
        .Fly(20, 82, climbWhileAccelerating, throttle: 1, rpm: 2450, pitch: 3)
        .Fly(2, 92, throttle: 1, rpm: 2500, pitch: 2)
        .Fly(5, 100, throttle: 0.7, rpm: 2300, pitch: 2);

    [Fact]
    public void The_recovery_with_the_flaps_up_passes_with_the_altitude_held()
    {
        var grade = Grade("slow-flight", "recovery", CleanRecovery(0));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_recovery_fails_when_the_power_is_allowed_to_raise_the_nose()
    {
        var grade = Grade("slow-flight", "recovery", CleanRecovery(700));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "altitude"));
    }

    /// <summary>Flaps 10° at 85 kts with the attitude and the airspeed kept, and the climb that follows or does not.</summary>
    private static Flight SameAttitude(double climb) => new Flight()
        .Fly(16, 85, rpm: 2000, pitch: 3)
        .Fly(7, 85, rpm: 2000, pitch: 3)
        .Fly(2, 85, 100, throttle: 0.8, rpm: 2300, flaps: 0.33, pitch: 3)
        .Fly(5, 85, climb, throttle: 0.9, rpm: 2400, flaps: 0.33, pitch: 3)
        .Fly(4, 85, rpm: 2100, pitch: 3)
        .Fly(5, 98, throttle: 0.7, rpm: 2300, pitch: 2);

    [Fact]
    public void With_the_attitude_and_the_airspeed_kept_the_flaps_make_the_aircraft_climb()
    {
        var grade = Grade("flaps", "lift", SameAttitude(350));

        Assert.True(grade.Tasks.All(t => t.Current is null), Why(grade));
        Assert.Equal(CheckStatus.Pass, Check(grade, "limits"));
    }

    [Fact]
    public void The_lift_part_waits_for_the_climb()
    {
        var grade = Grade("flaps", "lift", SameAttitude(50));

        Assert.Equal("watch", grade.Tasks[^1].Current!.StepId);
    }

    [Fact]
    public void The_flaps_go_down_in_stages_with_the_altitude_and_the_airspeed_kept()
    {
        var flight = new Flight().Opening()
            .Slow(2, 0.33).Slow(9, 0.33)
            .Slow(2, 0.67).Slow(9, 0.67)
            .Slow(2, 1).Slow(9, 1)
            .Slow(21, 1);

        var grade = Grade("slow-flight-flaps", "extend", flight);

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>Full power with flaps 30°, then the flaps raised in stages at the airspeeds given.</summary>
    private static Flight DirtyRecovery(double speedAtTwenty) => new Flight().Opening(1)
        .Fly(2, 66, throttle: 1, rpm: 2400, flaps: 1, pitch: 2)
        .Fly(3, speedAtTwenty, throttle: 1, rpm: 2400, flaps: 0.67, pitch: 2)
        .Fly(3, 76, throttle: 1, rpm: 2450, flaps: 0.33, pitch: 2)
        .Fly(2, 83, throttle: 1, rpm: 2450, pitch: 3)
        .Fly(2, 92, throttle: 1, rpm: 2500, pitch: 2)
        .Fly(5, 100, throttle: 0.7, rpm: 2300, pitch: 2);

    [Fact]
    public void The_recovery_with_flaps_passes_when_they_come_up_in_stages()
    {
        var grade = Grade("slow-flight-flaps", "recovery", DirtyRecovery(70));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_recovery_with_flaps_fails_when_the_flap_limit_is_passed_with_twenty_degrees_out()
    {
        var grade = Grade("slow-flight-flaps", "recovery", DirtyRecovery(90));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "flap-limit"));
    }
}
