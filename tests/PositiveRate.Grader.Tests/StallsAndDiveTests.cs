using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// The stall exercises (on the horn, the stall and recovery, past the critical angle, in a turn, power on, landing configuration, the trim stall) and the dive,
/// flown by a made-up aircraft that does exactly what each step asks: each part must be passable as written.
/// </summary>
public class StallsAndDiveTests
{
    /// <summary>A flight put together from stretches, each a steady state held for some seconds.</summary>
    private sealed class Flight
    {
        public List<TelemetrySample> Samples { get; } = [];
        private double _t = 100;
        private double _altitude = 7500;

        public Flight Fly(double seconds, double ias, double vs = 0, double bank = 0, double throttle = 0.7, double rpm = 2300, double pitch = 2, bool horn = false, double g = 1, double flaps = 0, double yoke = 0, double slip = 0, double roll = 0)
        {
            for (var i = 0; i < (int)(seconds * 10); i++)
            {
                _t += 0.1;
                _altitude += vs / 600;
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, PitchDeg = pitch, BankDeg = bank, VerticalSpeedFpm = vs, AirspeedKt = ias, AltitudeFtMsl = _altitude, HeightFtAgl = _altitude - 1500, HeadingDegTrue = 90,
                    ThrottleRatio = throttle, EngineRpm = rpm, SlipDeg = slip, StallWarning = horn, LoadFactorG = g, FlapRatio = flaps, YokePitchRatio = yoke, YokeRollRatio = roll, OnGround = false, Paused = false, SimRate = 1,
                });
            }
            return this;
        }

        public Flight Level() => Fly(17, 100);
        public Flight Glide(double seconds, double bank = 0) => Fly(seconds, 68, -700, bank, throttle: 0, rpm: 1100, pitch: -2);
    }

    private static GradeResult Grade(string exercise, string part, Flight flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Part(exercise, part), Strictness.Standard);

    private static string Why(GradeResult grade) => string.Join("; ",
        grade.Tasks.Where(t => t.Current is not null).Select(t => $"{t.TaskId} waits at {t.Current!.StepId}")
            .Concat(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status == CheckStatus.Fail).Select(c => $"{c.Id}: {c.Actual}")));

    private static CheckStatus Check(GradeResult grade, string id) => grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == id).Status;

    /// <summary>Slowed to the warning, held there in a descent, then the nose raised further and the descent grown.</summary>
    private static Flight PastTheWarning(double sinkWithNoseRaised) => new Flight().Level()
        .Fly(9, 100)
        .Fly(3, 80, throttle: 0, rpm: 1100, pitch: 5)
        .Fly(11.5, 52, -400, throttle: 0, rpm: 1000, pitch: 9, horn: true)
        .Fly(3.5, 50, sinkWithNoseRaised, throttle: 0, rpm: 1000, pitch: 12, horn: true, yoke: 1)
        .Fly(1.5, 60, -600, throttle: 0, rpm: 1100, pitch: -2)
        .Fly(2, 65, -300, throttle: 1, rpm: 2400, pitch: 0)
        .Fly(4, 75, 100, throttle: 1, rpm: 2500, pitch: 3);

    [Fact]
    public void Past_the_warning_every_step_is_reached_when_raising_the_nose_steepens_the_descent()
    {
        var grade = Grade("stall-deep", "deep", PastTheWarning(-700));

        Assert.True(grade.Tasks.All(t => t.Current is null), Why(grade));
        Assert.Contains("fly", grade.Tasks[^1].Milestones);
    }

    [Fact]
    public void Past_the_warning_the_part_waits_until_the_descent_has_grown()
    {
        var grade = Grade("stall-deep", "deep", PastTheWarning(-400));

        Assert.Equal("pull", grade.Tasks[^1].Current!.StepId);
    }

    /// <summary>Onto the horn, then held there for the seconds given, with the horn lost for a moment in the middle when a gap is given.</summary>
    private static Flight OnTheHorn(double seconds, double gap = 0) => new Flight().Level()
        .Fly(3, 90, throttle: 0, rpm: 1100, pitch: 4)
        .Fly(seconds / 2, 52, -300, throttle: 0, rpm: 1000, pitch: 9, horn: true)
        .Fly(gap, 55, -300, throttle: 0, rpm: 1000, pitch: 7)
        .Fly(seconds / 2, 52, 0, throttle: 0.6, rpm: 2100, pitch: 10, horn: true)
        .Fly(4, 65, 0, throttle: 0.7, rpm: 2200, pitch: 4);

    [Fact]
    public void Twenty_seconds_on_the_horn_pass_whether_descending_or_level()
    {
        Assert.True(Grade("stall-horn", "horn", OnTheHorn(21)).Passed);
        Assert.True(Grade("stall-horn", "horn", OnTheHorn(21, gap: 2)).Passed);
    }

    [Fact]
    public void Losing_the_horn_for_seconds_starts_the_twenty_again()
    {
        var grade = Grade("stall-horn", "horn", OnTheHorn(21, gap: 5));

        Assert.Equal("hold", grade.Tasks[^1].Current!.StepId);
    }

    /// <summary>A power-off stall to the break, then the recovery, with the horn coming back in the pull-out when asked.</summary>
    private static Flight StallAndRecovery(bool secondStall) => new Flight().Level()
        .Fly(3, 90, throttle: 0, rpm: 1100, pitch: 4)
        .Fly(3, 52, -200, throttle: 0, rpm: 1000, pitch: 12, horn: true)
        .Fly(1, 50, -800, throttle: 0, rpm: 1000, pitch: -2)
        .Fly(2, 60, -700, throttle: 1, rpm: 2400, pitch: -2)
        .Fly(secondStall ? 1.5 : 0, 58, -500, throttle: 1, rpm: 2400, pitch: 10, horn: true, g: 1.8)
        .Fly(4, 75, 400, throttle: 1, rpm: 2500, pitch: 7);

    [Fact]
    public void The_stall_and_recovery_passes_with_a_gentle_pull_out_and_fails_on_a_second_stall()
    {
        var clean = Grade("stall-recovery", "stall", StallAndRecovery(false));
        var hard = Grade("stall-recovery", "stall", StallAndRecovery(true));

        Assert.True(clean.Passed, Why(clean));
        Assert.Equal(CheckStatus.Fail, Check(hard, "secondary"));
    }

    [Fact]
    public void The_power_on_stall_passes_flown_straight()
    {
        // Slow flight held through the opening, the pause, and the landmark, then the power-on stall.
        var grade = Grade("stall-power-on", "power-on", new Flight()
            .Fly(22, 65, throttle: 0.45, rpm: 1900, pitch: 6)
            .Fly(3, 58, 300, throttle: 1, rpm: 2400, pitch: 16)
            .Fly(2, 48, 0, throttle: 1, rpm: 2400, pitch: 18, horn: true)
            .Fly(1, 48, -500, throttle: 1, rpm: 2400, pitch: 5)
            .Fly(2, 60, -200, throttle: 1, rpm: 2400, pitch: 3)
            .Fly(4, 74, 600, throttle: 1, rpm: 2500, pitch: 8));

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>Full flaps on a 65-knot approach, the stall, and the go-around with the flaps up a stage at a time.</summary>
    private static Flight LandingStall(double flapsAtOnce) => new Flight().Level()
        .Fly(4, 80, throttle: 0.3, rpm: 1500, pitch: 4, flaps: 1)
        .Fly(7, 65, -400, throttle: 0.3, rpm: 1500, pitch: 0, flaps: 1)
        .Fly(2, 55, -300, throttle: 0, rpm: 1000, pitch: 6, flaps: 1)
        .Fly(2, 45, -300, throttle: 0, rpm: 1000, pitch: 9, flaps: 1, horn: true)
        .Fly(1, 45, -700, throttle: 0, rpm: 1000, pitch: 3, flaps: 1)
        .Fly(2, 52, -500, throttle: 1, rpm: 2400, pitch: 2, flaps: 1)
        .Fly(1, 58, -100, throttle: 1, rpm: 2400, pitch: 4, flaps: flapsAtOnce)
        .Fly(4, 60, 300, throttle: 1, rpm: 2400, pitch: 6, flaps: flapsAtOnce)
        .Fly(2, 66, 300, throttle: 1, rpm: 2400, pitch: 6, flaps: 0.33)
        .Fly(3, 74, 500, throttle: 1, rpm: 2500, pitch: 7);

    [Fact]
    public void The_landing_configuration_stall_passes_with_the_flaps_up_in_stages()
    {
        var grade = Grade("stall-landing", "landing", LandingStall(0.67));

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>A trimmed approach with full flaps, then the go-around with the nose held at the pitch given.</summary>
    private static Flight TrimStall(double pitch) => new Flight().Level()
        .Fly(4, 80, throttle: 0.3, rpm: 1500, pitch: 4, flaps: 1)
        .Fly(7, 65, -400, throttle: 0.3, rpm: 1500, pitch: 0, flaps: 1)
        .Fly(2, 63, 100, throttle: 1, rpm: 2400, pitch: pitch, flaps: 1)
        .Fly(3, 60, 200, throttle: 1, rpm: 2400, pitch: 9, flaps: 0.67)
        .Fly(4, 60, 400, throttle: 1, rpm: 2400, pitch: 8, flaps: 0.67)
        .Fly(3, 68, 500, throttle: 1, rpm: 2500, pitch: 7);

    [Fact]
    public void The_trim_stall_go_around_passes_with_the_nose_held_and_fails_when_it_rises_too_far()
    {
        var held = Grade("stall-trim", "trim", TrimStall(10));
        var risen = Grade("stall-trim", "trim", TrimStall(18));

        Assert.True(held.Passed, Why(held));
        Assert.Equal(CheckStatus.Fail, Check(risen, "pitch"));
    }

    [Fact]
    public void The_ailerons_are_tried_for_twenty_seconds_on_the_horn_in_a_gentle_turn()
    {
        var grade = Grade("stall-ailerons", "ailerons", new Flight().Level()
            .Fly(3, 90, throttle: 0, rpm: 1100, pitch: 4)
            .Fly(2, 53, -300, throttle: 0, rpm: 1000, pitch: 9, horn: true)
            .Fly(24, 54, -300, bank: 15, throttle: 0, rpm: 1000, pitch: 9, horn: true)
            .Fly(4, 65, 0, throttle: 0.7, rpm: 2200, pitch: 4));

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>A gliding turn held into the stall until the nose falls, then the recovery in its order.</summary>
    private static Flight WingDrop(double fastest) => new Flight()
        .Glide(4).Glide(4, bank: 30)
        .Fly(3, 52, -600, bank: 30, throttle: 0, rpm: 1000, pitch: 9, horn: true, yoke: 1)
        .Fly(0.5, 55, -1200, bank: 50, throttle: 0, rpm: 1000, pitch: -5, horn: true, yoke: 1)
        .Fly(1.5, 60, -1500, bank: 50, throttle: 0, rpm: 1100, pitch: -12, yoke: 1)
        .Fly(2, fastest, -1800, throttle: 0, rpm: 1500, pitch: -10)
        .Fly(4, 90, -100, throttle: 0.8, rpm: 2300, pitch: 3, g: 1.6)
        .Fly(4, 75, 500, throttle: 1, rpm: 2500, pitch: 8);

    [Fact]
    public void The_wing_drop_passes_with_the_power_off_and_the_airspeed_kept_below_the_red_line()
    {
        var grade = Grade("stall-ailerons", "wing-drop", WingDrop(110));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_wing_drop_fails_when_the_recovery_passes_the_red_line()
    {
        var grade = Grade("stall-ailerons", "wing-drop", WingDrop(170));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "vne"));
    }

    /// <summary>The dive to 155 kts and the recovery, pulled out at the load factor given.</summary>
    private static Flight Dive(double pullG) => new Flight().Level()
        .Fly(3, 105, -300, throttle: 0.3, rpm: 1500, pitch: -3)
        .Fly(3, 152, -4500, throttle: 0.3, rpm: 2300, pitch: -22)
        .Fly(6, 155, -3500, throttle: 0.3, rpm: 2350, pitch: -13)
        .Fly(2, 150, -3000, throttle: 0, rpm: 2100, pitch: -10)
        .Fly(3, 115, 500, throttle: 0, rpm: 1600, pitch: 8, g: pullG)
        .Fly(2, 98, 800, throttle: 0.8, rpm: 2400, pitch: 9)
        .Fly(4, 78, 600, throttle: 1, rpm: 2500, pitch: 8);

    [Fact]
    public void The_dive_passes_with_a_gentle_recovery()
    {
        var grade = Grade("dive", "main", Dive(1.8));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_dive_fails_when_the_recovery_is_pulled_too_hard()
    {
        var grade = Grade("dive", "main", Dive(3.1));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "g-limit"));
    }

    /// <summary>Released in a 15° bank and watched, then put nose low and steeper to 130 KIAS and 45°, then power, wings, and nose, in that order.</summary>
    private static Flight Spiral(double pullG) => new Flight().Level()
        .Fly(11, 105)
        .Fly(3, 105, bank: 15)
        .Fly(16, 105, -100, bank: 16)
        .Fly(4, 132, -1800, bank: 45, pitch: -10)
        .Fly(1, 132, -1800, bank: 45, throttle: 0, rpm: 1500, pitch: -10)
        .Fly(2, 128, -1500, throttle: 0, rpm: 1500, pitch: -8)
        .Fly(2, 115, -600, throttle: 0, rpm: 1400, pitch: 0, g: pullG)
        .Fly(4, 105, 0, throttle: 0.7, rpm: 2300, pitch: 1);

    [Fact]
    public void The_spiral_passes_with_the_wings_levelled_before_a_gentle_pull()
    {
        var grade = Grade("adv-spiral", "main", Spiral(1.4));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_spiral_fails_when_the_recovery_is_pulled_too_hard()
    {
        var grade = Grade("adv-spiral", "main", Spiral(2.8));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "g-limit"));
    }
}
