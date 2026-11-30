using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// The lessons written for Navigraph's lesson 9 (the pattern at altitude, the turn to final, the touch-and-go),
/// flown by a made-up aircraft that does exactly what each step asks: each part must be passable as written, and fail on what it grades.
/// </summary>
public class TrafficPatternTests
{
    /// <summary>A flight put together from stretches. Values given a "to" change evenly over the stretch; a turn rate changes the heading.</summary>
    private sealed class Flight
    {
        public List<TelemetrySample> Samples { get; } = [];
        private double _t = 100;
        private double _altitude = 4000;
        private double _heading = 90;
        private double _offset;
        private double _along;

        public Flight At(double along, double offset) { _along = along; _offset = offset; return this; }

        public Flight Fly(double seconds, double ias, double vs = 0, double bank = 0, double turn = 0, double rpm = 2300, double throttle = 0.7,
            double flaps = 0, double? toIas = null, double? toOffset = null, double? toAlong = null, double slip = 0,
            bool ground = false, bool nose = false)
        {
            var n = (int)(seconds * 10);
            var (fromOffset, fromAlong) = (_offset, _along);
            for (var i = 0; i < n; i++)
            {
                var f = (i + 1) / (double)n;
                _t += 0.1;
                _altitude += vs / 600;
                _heading = (_heading + turn * 0.1 + 360) % 360;
                if (toOffset is { } o) _offset = fromOffset + (o - fromOffset) * f;
                if (toAlong is { } a) _along = fromAlong + (a - fromAlong) * f;
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, PitchDeg = 2, BankDeg = bank, VerticalSpeedFpm = vs, AirspeedKt = ias + ((toIas ?? ias) - ias) * f, AltitudeFtMsl = _altitude,
                    HeightFtAgl = ground ? 0 : 500, HeightAboveRunwayFt = ground ? 0 : 500, HeadingDegTrue = _heading, ThrottleRatio = throttle, EngineRpm = rpm, SlipDeg = slip,
                    FlapRatio = flaps, CenterlineOffsetM = _offset, RunwayAlongM = _along, GlidepathDeg = 3, StallWarning = false, LoadFactorG = 1,
                    OnGround = ground, NoseGearOnGround = nose, LeftGearOnGround = ground, RightGearOnGround = ground, Paused = false, SimRate = 1,
                });
            }
            return this;
        }

        public Flight Level() => Fly(17, 105, throttle: 0.7, rpm: 2300);
    }

    private static GradeResult Grade(string exercise, string part, Flight flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Part(exercise, part), Strictness.Standard);

    private static string Why(GradeResult grade) => string.Join("; ",
        grade.Tasks.Where(t => t.Current is not null).Select(t => $"{t.TaskId} waits at {t.Current!.StepId}")
            .Concat(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status == CheckStatus.Fail).Select(c => $"{c.Id}: {c.Actual}")));

    private static CheckStatus Check(GradeResult grade, string id) => grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == id).Status;

    [Fact]
    public void The_climb_and_crosswind_turn_pass_at_seventy_five()
    {
        var flight = new Flight().Level()
            .Fly(2, 100, throttle: 1, rpm: 2500)
            .Fly(8, 75, vs: 700, throttle: 1, rpm: 2500)
            .Fly(52, 75, vs: 700, throttle: 1, rpm: 2500)
            .Fly(5, 75, vs: 600, throttle: 1, rpm: 2500)
            .Fly(22, 75, vs: 600, bank: -20, turn: -4.2, throttle: 1, rpm: 2500)
            .Fly(3, 75, vs: 600, throttle: 1, rpm: 2500);
        while (flight.Samples[^1].AltitudeFtMsl < 4000 + 990) flight.Fly(0.5, 75, vs: 600, throttle: 1, rpm: 2500);
        flight.Fly(8, 90, rpm: 2300);

        var grade = Grade("pattern-legs", "upwind", flight);

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void Downwind_slows_to_eighty_level_with_flaps_ten()
    {
        var flight = new Flight().Level()
            .Fly(9, 100)
            .Fly(2, 100, rpm: 2000)
            .Fly(2, 100, toIas: 90, rpm: 2000, flaps: 0.33)
            .Fly(10, 90, toIas: 80, rpm: 2000, flaps: 0.33)
            .Fly(27, 80, rpm: 2000, flaps: 0.33);

        var grade = Grade("pattern-legs", "downwind", flight);

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>Downwind configuration, the power reduction, the look, the 90° turn at the given airspeed, then base at 75 descending.</summary>
    private static Flight BaseTurn(double turnSpeed) => new Flight()
        .Fly(8, 80, rpm: 2000, flaps: 0.33)
        .Fly(2, 80, rpm: 1700, flaps: 0.33)
        .Fly(5, 80, vs: -300, rpm: 1700, flaps: 0.33)
        .Fly(16, turnSpeed, vs: -500, bank: -30, turn: -6, rpm: 1700, flaps: 0.33)
        .Fly(2, 78, vs: -500, rpm: 1700, flaps: 0.66)
        .Fly(8, 75, vs: -500, rpm: 1700, flaps: 0.66)
        .Fly(17, 75, vs: -500, rpm: 1700, flaps: 0.66);

    [Fact]
    public void The_turn_to_base_passes_with_the_nose_held_up()
    {
        var grade = Grade("pattern-legs", "base-turn", BaseTurn(78));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_turn_to_base_fails_when_the_nose_drops_past_eighty_five()
    {
        var grade = Grade("pattern-legs", "base-turn", BaseTurn(90));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "nose-drop"));
    }

    /// <summary>Base configuration, the look, the 90° turn at the given bank, final at 70, then the go-around.</summary>
    private static Flight FinalTurn(double bank) => new Flight()
        .Fly(8, 75, vs: -500, rpm: 1700, throttle: 0.4, flaps: 0.66)
        .Fly(5, 75, vs: -500, rpm: 1700, throttle: 0.4, flaps: 0.66)
        .Fly(90 / (bank * 0.2), 75, vs: -500, bank: -bank, turn: -bank * 0.2, rpm: 1700, throttle: 0.4, flaps: 0.66)
        .Fly(2, 72, vs: -450, rpm: 1700, throttle: 0.4, flaps: 1)
        .Fly(8, 70, vs: -400, rpm: 1700, throttle: 0.4, flaps: 1)
        .Fly(17, 70, vs: -400, rpm: 1700, throttle: 0.4, flaps: 1)
        .Fly(4, 68, vs: 300, rpm: 2500, throttle: 1, flaps: 0.66);

    [Fact]
    public void The_turn_to_final_passes_at_thirty_degrees()
    {
        var grade = Grade("pattern-legs", "final-turn", FinalTurn(28));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_turn_to_final_fails_when_steepened_past_thirty()
    {
        var grade = Grade("pattern-legs", "final-turn", FinalTurn(40));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "bank"));
    }

    /// <summary>A left base 1,100 m from the centerline, the late turn at the given bank passing 100 m through it, and back to it.</summary>
    private static Flight Overshoot(double bank) => new Flight().At(-2300, -1100)
        .Fly(4, 75, vs: -500, flaps: 0.66, rpm: 1700, toOffset: -1000)
        .Fly(20, 75, vs: -500, flaps: 0.66, rpm: 1700, toOffset: -160)
        .Fly(8, 75, vs: -500, flaps: 0.66, rpm: 1700, bank: -bank, toOffset: 100, toAlong: -2000)
        .Fly(15, 72, vs: -400, flaps: 1, rpm: 1700, bank: 10, toOffset: 0, toAlong: -1500)
        .Fly(12, 70, vs: -400, flaps: 1, rpm: 1700, toAlong: -1200);

    [Fact]
    public void An_overshoot_let_go_at_thirty_degrees_and_corrected_passes()
    {
        var grade = Grade("final-turn", "overshoot", Overshoot(28));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void An_overshoot_tightened_past_thirty_degrees_fails()
    {
        var grade = Grade("final-turn", "overshoot", Overshoot(40));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "bank"));
    }

    [Fact]
    public void An_undershoot_waited_out_passes_and_one_that_crosses_the_centerline_fails()
    {
        Flight Undershoot(double through) => new Flight().At(-2300, -1100)
            .Fly(4, 75, vs: -500, flaps: 0.66, rpm: 1700, toOffset: -1000)
            .Fly(6, 75, vs: -500, flaps: 0.66, rpm: 1700, toOffset: -700)
            .Fly(5, 75, vs: -500, flaps: 0.66, rpm: 1700, bank: -20, toOffset: -500)
            .Fly(12, 75, vs: -500, flaps: 0.66, rpm: 1700, bank: -20, toOffset: -300, toAlong: -2000)
            .Fly(10, 75, vs: -500, flaps: 0.66, rpm: 1700, toOffset: -120)
            .Fly(10, 72, vs: -400, flaps: 1, rpm: 1700, bank: -12, toOffset: through, toAlong: -1500)
            .Fly(25, 70, vs: -400, flaps: 1, rpm: 1700, toOffset: 0, toAlong: -1000);

        var passed = Grade("final-turn", "undershoot", Undershoot(0));
        var crossed = Grade("final-turn", "undershoot", Undershoot(60));

        Assert.True(passed.Passed, Why(passed));
        Assert.False(crossed.Passed);
        Assert.Equal(CheckStatus.Fail, Check(crossed, "no-overshoot"));
    }

    /// <summary>Touchdown, the nosewheel, then the flaps and the power in the order given, the roll, the rotation, and the climb.</summary>
    private static Flight TouchAndGo(bool powerFirst)
    {
        var flight = new Flight().At(200, 0)
            .Fly(1.5, 58, ground: true, throttle: 0, rpm: 900, flaps: 1, toAlong: 245)
            .Fly(1, 55, ground: true, nose: true, throttle: 0, rpm: 900, flaps: 1, toAlong: 270);
        flight = powerFirst
            ? flight.Fly(2, 52, ground: true, nose: true, throttle: 1, rpm: 2400, flaps: 1, toAlong: 320).Fly(2, 52, ground: true, nose: true, throttle: 1, rpm: 2400, flaps: 0)
            : flight.Fly(2, 52, ground: true, nose: true, throttle: 0, rpm: 900, flaps: 0, toAlong: 320).Fly(2, 52, ground: true, nose: true, throttle: 1, rpm: 2400, flaps: 0);
        return flight
            .Fly(8, 52, toIas: 55, ground: true, nose: true, throttle: 1, rpm: 2400, toAlong: 500)
            .Fly(2, 56, vs: 400, throttle: 1, rpm: 2400)
            .Fly(10, 70, toIas: 75, vs: 700, throttle: 1, rpm: 2400)
            .Fly(5, 75, vs: 700, throttle: 1, rpm: 2400);
    }

    [Fact]
    public void A_touch_and_go_with_the_flaps_up_before_the_power_passes()
    {
        var grade = Grade("touch-and-go", "main", TouchAndGo(powerFirst: false));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_touch_and_go_with_the_power_before_the_flaps_fails()
    {
        var grade = Grade("touch-and-go", "main", TouchAndGo(powerFirst: true));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "flaps-first"));
    }
}
