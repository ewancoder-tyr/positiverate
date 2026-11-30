using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// The lessons written for Navigraph's lessons 7 and 8 (the takeoff, the landing, the go-around, the approach corrections, the flare),
/// flown by a made-up aircraft that does exactly what each step asks: each part must be passable as written, and fail on what it grades.
/// </summary>
public class TakeoffsAndLandingsTests
{
    private const double FeetPerMeter = 3.281;
    private const double Tan3 = 0.0524;

    /// <summary>A flight put together from stretches. Along the runway it moves at its airspeed; on the glidepath its height follows the 3° path.</summary>
    private sealed class Flight
    {
        public List<TelemetrySample> Samples { get; } = [];
        private double _t = 100;
        private double _along;
        private double _height;
        private double _offset;
        private double _altitude = 1000;

        /// <summary>The 3° path, aimed 300 m past the threshold.</summary>
        private static double PathHeight(double along) => Math.Max(0, (300 - along) * Tan3 * FeetPerMeter);

        public Flight At(double along, double height) { _along = along; _height = height; return this; }

        /// <summary>Airspeed, throttle, and height (when given) change evenly over the stretch; everything else holds.</summary>
        public Flight Fly(double seconds, double ias, double? toIas = null, double throttle = 0.35, double? toThrottle = null, double? toHeight = null,
            bool onPath = false, double vs = -400, double flaps = 1, bool ground = false, bool nose = false, double g = 1, double bank = 0, double groundVs = 0,
            double brake = 0, double offset = double.NaN, double? toOffset = null, double glidepath = 3, double pitch = 0, double slip = 0)
        {
            var n = (int)(seconds * 10);
            var fromIas = ias;
            var fromThrottle = throttle;
            var fromHeight = _height;
            var fromOffset = double.IsNaN(offset) ? _offset : offset;
            for (var i = 0; i < n; i++)
            {
                var f = (i + 1) / (double)n;
                var speed = fromIas + ((toIas ?? fromIas) - fromIas) * f;
                _t += 0.1;
                _along += speed * 0.5144 * 0.1;
                var height = onPath ? PathHeight(_along) : toHeight is { } h ? fromHeight + (h - fromHeight) * f : _height;
                _altitude += height - _height;
                _height = height;
                _offset = fromOffset + ((toOffset ?? fromOffset) - fromOffset) * f;
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, AirspeedKt = speed, GroundSpeedKt = speed, VerticalSpeedFpm = ground ? groundVs : vs, PitchDeg = pitch, BankDeg = bank, SlipDeg = slip,
                    HeadingDegTrue = 90, AltitudeFtMsl = _altitude, HeightFtAgl = _height, HeightAboveRunwayFt = _height,
                    RunwayAlongM = _along, CenterlineOffsetM = _offset, GlidepathDeg = ground ? null : glidepath,
                    ThrottleRatio = fromThrottle + ((toThrottle ?? fromThrottle) - fromThrottle) * f, FlapRatio = flaps,
                    OnGround = ground, NoseGearOnGround = nose, LeftGearOnGround = ground, RightGearOnGround = ground,
                    LeftBrakeRatio = brake, RightBrakeRatio = brake, LoadFactorG = g, StallWarning = false, Paused = false, SimRate = 1,
                });
            }
            return this;
        }
    }

    private static GradeResult Grade(string exercise, string part, Flight flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Part(exercise, part), Strictness.Standard);

    private static string Why(GradeResult grade) => string.Join("; ",
        grade.Tasks.Where(t => t.Current is not null).Select(t => $"{t.TaskId} waits at {t.Current!.StepId}")
            .Concat(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status == CheckStatus.Fail).Select(c => $"{c.Id}: {c.Actual}")));

    private static CheckStatus Check(GradeResult grade, string id) => grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == id).Status;

    /// <summary>
    /// Lined up with flaps 10°, the roll, the rotation at 55, the nose lowered to accelerate to 75, the climb at 75 with the flaps up at 300 ft,
    /// then on at the given airspeed, the ball centered throughout or off by the given degrees in the initial climb.
    /// </summary>
    private static Flight Takeoff(double climbSpeed, double slip = 0) => new Flight().At(0, 0)
        .Fly(3, 0, ground: true, nose: true, throttle: 0, flaps: 0.33)
        .Fly(15, 1, toIas: 55, ground: true, nose: true, throttle: 1, flaps: 0.33)
        .Fly(2, 56, toHeight: 15, vs: 400, throttle: 1, flaps: 0.33, pitch: 10)
        .Fly(6, 58, toIas: 75, toHeight: 50, vs: 300, throttle: 1, flaps: 0.33, pitch: 4, slip: slip)
        .Fly(30, 75, toHeight: 330, vs: 600, throttle: 1, flaps: 0.33, pitch: 7, slip: slip)
        .Fly(5, 75, toHeight: 400, vs: 700, throttle: 1, flaps: 0, pitch: 7)
        .Fly(90, climbSpeed, toHeight: 1050, vs: 700, throttle: 1, flaps: 0, pitch: 7);

    [Fact]
    public void The_takeoff_passes_with_flaps_ten_at_seventy_five_on_the_centerline()
    {
        var grade = Grade("takeoff", "main", Takeoff(75));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_takeoff_fails_when_the_climb_is_flown_slow()
    {
        var grade = Grade("takeoff", "main", Takeoff(66));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "climb-speed"));
    }

    [Fact]
    public void The_takeoff_fails_when_the_ball_is_out_in_the_initial_climb()
    {
        var grade = Grade("takeoff", "main", Takeoff(75, slip: 3));

        Assert.Equal(CheckStatus.Fail, Check(grade, "ball"));
    }

    [Fact]
    public void The_takeoff_waits_at_the_line_up_until_the_flaps_are_ten()
    {
        var flight = new Flight().At(0, 0).Fly(5, 0, ground: true, nose: true, throttle: 0, flaps: 0);
        var grade = Grade("takeoff", "main", flight);

        Assert.Equal("lined", grade.Tasks.Single().Current?.StepId);
    }

    /// <summary>
    /// Final at 70 kts on the path, short final slowed to 61 starting at the given distance, the flare with the power taken off over the given
    /// seconds, the touchdown on the main wheels, the nosewheel lowered (a second later, or at once when quickNose), then the brakes from the given moment.
    /// </summary>
    private static Flight Landing(double slowFrom = -900, double powerOffSeconds = 3, bool brakeEarly = false, bool flat = false, bool brakeWithNose = false,
        bool quickNose = false)
    {
        var flight = new Flight().At(-5500, 0).Fly(1, 70, onPath: true);
        while (flight.Samples[^1].RunwayAlongM < slowFrom) flight.Fly(1, 70, onPath: true);
        flight.Fly(6, 70, toIas: 61, onPath: true, throttle: 0.3);
        while (flight.Samples[^1].RunwayAlongM < -10) flight.Fly(0.5, 61, onPath: true, throttle: 0.3);
        var brake = brakeEarly ? 0.5 : 0;
        return flight
            .Fly(1, 61, toHeight: 18, vs: -350, throttle: 0.3)
            .Fly(powerOffSeconds, 60, toIas: 56, toHeight: 2, vs: -200, throttle: 0.3, toThrottle: 0.05, pitch: 4)
            .Fly(2, 56, toIas: 52, toHeight: 0, vs: -100, throttle: 0.05, pitch: 6)
            .Fly(0.2, 52, ground: true, nose: flat, throttle: 0, g: 1.15, pitch: 6, brake: brake)
            .Fly(quickNose ? 0.1 : 0.8, 52, toIas: 48, ground: true, throttle: 0, g: 1.15, pitch: 6, brake: brake)
            .Fly(1, 48, toIas: 45, ground: true, nose: true, throttle: 0, brake: brakeWithNose ? 0.6 : brake)
            .Fly(6, 45, toIas: 15, ground: true, nose: true, throttle: 0, brake: 0.5);
    }

    [Fact]
    public void A_stable_approach_and_a_gentle_landing_on_the_main_wheels_pass()
    {
        var grade = Grade("landing", "main", Landing());

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void Slowing_to_sixty_one_only_as_the_threshold_passes_fails()
    {
        var grade = Grade("landing", "main", Landing(slowFrom: -250));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "s61-speed"));
    }

    [Fact]
    public void How_fast_the_power_comes_off_in_the_flare_is_shown_and_not_graded()
    {
        // The landing is judged by its result (the sink rate, the main wheels first), not by the throttle's speed.
        var grade = Grade("landing", "main", Landing(powerOffSeconds: 0.3));

        Assert.True(grade.Passed, Why(grade));
        Assert.Equal(CheckStatus.NotChecked, Check(grade, "flare-power"));
    }

    [Fact]
    public void A_flat_touchdown_fails_even_when_the_nosewheel_bounces_up_again()
    {
        // Seen in the sim: all three wheels touched together, then the nose lifted for a moment.
        var grade = Grade("landing", "main", Landing(flat: true));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "mains-first"));
    }

    [Fact]
    public void The_main_wheels_first_pass_however_soon_the_nosewheel_follows()
    {
        // Seen in the sim: the mains touched, the nose followed 0.4 s later, inside the 0.3 s the touchdown step is held for.
        var grade = Grade("landing", "main", Landing(quickNose: true));

        Assert.Equal(CheckStatus.Pass, Check(grade, "mains-first"));
    }

    [Fact]
    public void Braking_the_moment_the_nosewheel_is_down_is_not_early()
    {
        var grade = Grade("landing", "main", Landing(brakeWithNose: true));

        Assert.Equal(CheckStatus.Pass, Check(grade, "no-early-brake"));
        Assert.Equal(CheckStatus.Pass, Check(grade, "no-early-brake-right"));
    }

    [Fact]
    public void Braking_before_the_nosewheel_is_down_fails()
    {
        var grade = Grade("landing", "main", Landing(brakeEarly: true));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "no-early-brake"));
    }

    /// <summary>Down into the flare over the runway, then the go-around with the flaps in stages, touching the runway or not.</summary>
    private static Flight LowGoAround(bool touches)
    {
        var flight = new Flight().At(-800, 0).Fly(1, 63, onPath: true);
        while (flight.Samples[^1].RunwayAlongM < 0) flight.Fly(1, 63, onPath: true);
        flight.Fly(2, 62, toHeight: 12, vs: -300, pitch: 3);
        if (touches) flight.Fly(1, 60, toHeight: 0, ground: true, throttle: 0.9);
        return flight
            .Fly(2, 62, toHeight: 12, vs: 0, throttle: 1, pitch: 3)
            .Fly(2, 63, toHeight: 20, vs: 200, throttle: 1, flaps: 0.67, pitch: 4)
            .Fly(3, 64, toIas: 70, toHeight: 40, vs: 300, throttle: 1, flaps: 0.33, pitch: 5)
            .Fly(5, 75, toHeight: 100, vs: 600, throttle: 1, flaps: 0.33, pitch: 7)
            .Fly(25, 75, toHeight: 310, vs: 600, throttle: 1, flaps: 0.33, pitch: 7)
            .Fly(25, 75, toHeight: 560, vs: 600, throttle: 1, flaps: 0, pitch: 7);
    }

    [Fact]
    public void The_go_around_from_the_flare_passes_without_touching()
    {
        var grade = Grade("go-around", "low", LowGoAround(touches: false));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_go_around_from_the_flare_fails_when_the_wheels_touch()
    {
        var grade = Grade("go-around", "low", LowGoAround(touches: true));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "no-touch"));
    }

    /// <summary>A long final at 70 kts on the path, with flaps 30°.</summary>
    private static Flight LongFinal() => new Flight().At(-9000, 0).Fly(8, 70, onPath: true);

    [Fact]
    public void High_and_low_on_the_path_and_back_pass_with_the_airspeed_kept()
    {
        var flight = LongFinal()
            .Fly(4, 70, glidepath: 3.5, onPath: true, throttle: 0.45)
            .Fly(6, 70, onPath: true)
            .Fly(3, 70, glidepath: 2.6, onPath: true, throttle: 0.3)
            .Fly(6, 70, onPath: true);

        var grade = Grade("approach-corrections", "path", flight);

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void Going_high_fails_when_the_airspeed_is_let_go()
    {
        var flight = LongFinal()
            .Fly(4, 70, toIas: 60, glidepath: 3.5, onPath: true, throttle: 0.45)
            .Fly(6, 60, toIas: 70, onPath: true)
            .Fly(3, 70, glidepath: 2.6, onPath: true, throttle: 0.3)
            .Fly(6, 70, onPath: true);

        var grade = Grade("approach-corrections", "path", flight);

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "speed"));
    }

    [Fact]
    public void Fast_and_slow_on_the_path_and_back_to_seventy_pass()
    {
        var flight = LongFinal()
            .Fly(6, 70, toIas: 80, onPath: true, throttle: 0.45)
            .Fly(3, 80, onPath: true, throttle: 0.45)
            .Fly(4, 80, toIas: 70, onPath: true)
            .Fly(8, 70, onPath: true)
            .Fly(4, 70, toIas: 65, onPath: true, throttle: 0.25)
            .Fly(3, 65, onPath: true, throttle: 0.25)
            .Fly(4, 65, toIas: 70, onPath: true)
            .Fly(8, 70, onPath: true);

        var grade = Grade("approach-corrections", "speed", flight);

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>Off the centerline 50 m each way and back, lined up by the given distance from the threshold or later.</summary>
    private static Flight OffAndBack(double start) => new Flight().At(start, 0).Fly(8, 70, onPath: true, offset: 0)
        .Fly(15, 70, onPath: true, toOffset: -50, bank: -10)
        .Fly(15, 70, onPath: true, toOffset: 0, bank: 10)
        .Fly(6, 70, onPath: true)
        .Fly(15, 70, onPath: true, toOffset: 50, bank: 10)
        .Fly(15, 70, onPath: true, toOffset: 0, bank: -10)
        .Fly(6, 70, onPath: true);

    [Fact]
    public void Off_the_centerline_and_back_passes_when_lined_up_well_before_short_final()
    {
        var grade = Grade("approach-corrections", "centerline", OffAndBack(-9000));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void Off_the_centerline_and_back_fails_when_lined_up_only_on_short_final()
    {
        var grade = Grade("approach-corrections", "centerline", OffAndBack(-3700));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "early"));
    }

    /// <summary>Over the runway, held a few feet off with power, settled onto the main wheels at the sink rate given, then the touch-and-go.</summary>
    private static Flight TouchWithPower(double sink) => new Flight().At(100, 15)
        .Fly(3, 60, toHeight: 4, vs: -200, throttle: 0.3, pitch: 4)
        .Fly(4, 58, toIas: 50, toHeight: 3, vs: -20, throttle: 0.25, pitch: 7)
        .Fly(2, 50, toIas: 48, toHeight: 0, vs: -50, throttle: 0.2, pitch: 8)
        .Fly(1, 48, ground: true, groundVs: -sink, throttle: 0.2, pitch: 8)
        .Fly(1, 47, ground: true, nose: true, throttle: 0.2, flaps: 0)
        .Fly(6, 48, toIas: 56, ground: true, nose: true, throttle: 1, flaps: 0)
        .Fly(2, 57, toHeight: 15, vs: 400, throttle: 1, flaps: 0, pitch: 8);

    [Fact]
    public void A_touch_with_power_passes_when_it_is_gentle()
    {
        var grade = Grade("flare", "touch-power", TouchWithPower(50));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_touch_with_power_that_comes_early_is_graded_not_stranded()
    {
        // Seen in the sim: the aircraft settled before any hold-off; the part must still finish.
        var flight = new Flight().At(100, 15)
            .Fly(3, 60, toHeight: 4, vs: -200, throttle: 0.3, pitch: 4)
            .Fly(2.5, 60, toHeight: 2, vs: -100, throttle: 0.3, pitch: 4)
            .Fly(1, 60, ground: true, throttle: 0.3, pitch: 4)
            .Fly(1, 58, ground: true, nose: true, throttle: 0.3, flaps: 0)
            .Fly(2, 58, ground: true, nose: true, throttle: 1, flaps: 0)
            .Fly(2, 58, toHeight: 15, vs: 400, throttle: 1, flaps: 0, pitch: 8);

        var grade = Grade("flare", "touch-power", flight);

        Assert.All(grade.Tasks, t => Assert.Null(t.Current));
        Assert.Equal(CheckStatus.Fail, Check(grade, "touch-speed"));
    }

    [Fact]
    public void The_touchdown_is_graded_by_its_sink_rate_and_its_load_factor_is_shown_without_a_grade()
    {
        // From a real landing at level 2: a gentle sink as the wheels met the runway, and a single sample of 1.42 G there.
        var flight = new Flight().At(100, 15)
            .Fly(3, 60, toHeight: 4, vs: -200, throttle: 0.3, pitch: 4)
            .Fly(4, 58, toIas: 50, toHeight: 3, vs: -20, throttle: 0.25, pitch: 7)
            .Fly(2, 50, toIas: 48, toHeight: 0, vs: -50, throttle: 0.2, pitch: 8)
            .Fly(0.1, 48, ground: true, groundVs: -90, g: 1.42, throttle: 0.2, pitch: 8)
            .Fly(0.9, 48, ground: true, throttle: 0.2, pitch: 8)
            .Fly(1, 47, ground: true, nose: true, throttle: 0.2, flaps: 0)
            .Fly(6, 48, toIas: 56, ground: true, nose: true, throttle: 1, flaps: 0)
            .Fly(2, 57, toHeight: 15, vs: 400, throttle: 1, flaps: 0, pitch: 8);

        var checks = ExerciseGrader.Grade(flight.Samples, TestSyllabus.Part("flare", "touch-power"), Strictness.Standard with { Level = 2 }).Tasks.SelectMany(t => t.Checks).ToList();
        var sink = checks.Single(c => c.Id == "touchdown-sink");
        var g = checks.Single(c => c.Id == "touchdown-g");

        Assert.Equal(CheckStatus.Pass, sink.Status);
        Assert.Equal("Up to 90 ft/min", sink.Actual);
        Assert.Equal("Up to 1.4 G", g.Actual);
        Assert.NotEqual(CheckStatus.Fail, g.Status);
        // 90 ft/min against the gear's design point of 510 ft/min at 2.67 G: about 1.29 G, shown and never graded.
        var load = checks.Single(c => c.Id == "touchdown-load");
        Assert.Equal("About 1.3 G", load.Actual);
        Assert.Equal(CheckStatus.NotChecked, load.Status);
    }

    [Fact]
    public void A_touch_with_power_fails_when_it_is_firm()
    {
        var grade = Grade("flare", "touch-power", TouchWithPower(350));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "touchdown-sink"));
    }

    /// <summary>The threshold at 61, the flare with the power taken off over the given seconds, the touchdown, then the touch-and-go.</summary>
    private static Flight FlareToIdle(double powerOffSeconds) => new Flight().At(-300, 0)
        .Fly(9, 61, onPath: true, throttle: 0.3)
        .Fly(1, 61, toHeight: 18, vs: -350, throttle: 0.3)
        .Fly(powerOffSeconds, 60, toIas: 56, toHeight: 2, vs: -200, throttle: 0.3, toThrottle: 0.05, pitch: 4)
        .Fly(2, 56, toIas: 52, toHeight: 0, vs: -100, throttle: 0.05, pitch: 6)
        .Fly(1, 52, ground: true, throttle: 0, g: 1.15, pitch: 6)
        .Fly(1, 50, ground: true, nose: true, throttle: 0, flaps: 0)
        .Fly(6, 50, toIas: 56, ground: true, nose: true, throttle: 1, flaps: 0)
        .Fly(2, 57, toHeight: 15, vs: 400, throttle: 1, flaps: 0, pitch: 8);

    [Fact]
    public void The_flare_to_idle_passes_with_the_power_taken_off_smoothly()
    {
        var grade = Grade("flare", "flare-idle", FlareToIdle(3));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_flare_to_idle_with_the_power_cut_at_once_is_graded_by_its_touchdown()
    {
        // Chopped at 18 ft, this flight comes down short of the touchdown zone: that, not the throttle's speed, is what fails it.
        var grade = Grade("flare", "flare-idle", FlareToIdle(0.3));

        Assert.Equal(CheckStatus.NotChecked, Check(grade, "flare-power"));
        Assert.Equal(CheckStatus.Fail, Check(grade, "touchdown-zone"));
    }
}
