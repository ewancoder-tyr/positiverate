using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// The technique drills of the Practice tab flown in the air, by a made-up aircraft that moves toward whatever it is told at a fixed pace,
/// to show that every part can be completed and that its checks tell a good run from a poor one. The aircraft is not a C172: its limits say nothing about the drills' own.
/// </summary>
public class AirDrillTests
{
    /// <summary>An aircraft that turns with its bank as a coordinated one does, unless told it is cross-controlled.</summary>
    private sealed class Air
    {
        private double _t = 100;

        public double Heading { get; private set; } = 90;
        public double Altitude { get; private set; } = 5000;
        public double Bank { get; private set; }
        public double Pitch { get; private set; } = 2;
        public double Airspeed { get; private set; } = 100;
        public double Vs { get; private set; }
        public double Throttle { get; private set; } = 0.7;
        public double Flaps { get; private set; }
        public double Yoke { get; private set; }
        public double Slip { get; private set; }

        public List<TelemetrySample> Samples { get; } = [];

        /// <summary>What it is moving toward: each stays until it is given again.</summary>
        private double _bankTo, _pitchTo = 2, _airspeedTo = 100, _vsTo, _throttleTo = 0.7, _flapsTo, _yokeTo, _slipTo;

        /// <param name="crossed">Opposite rudder holds the heading whatever the bank.</param>
        /// <param name="yaw">A heading change of the student's own, in degrees a second: the nose let go with the power.</param>
        public Air Fly(double seconds, double? bank = null, double? pitch = null, double? airspeed = null, double? vs = null, double? throttle = null,
            double? flaps = null, double? yoke = null, double? slip = null, bool crossed = false, double yaw = 0, double rollRate = 15, double speedRate = 2)
        {
            (_bankTo, _pitchTo, _airspeedTo, _vsTo) = (bank ?? _bankTo, pitch ?? _pitchTo, airspeed ?? _airspeedTo, vs ?? _vsTo);
            (_throttleTo, _flapsTo, _yokeTo, _slipTo) = (throttle ?? _throttleTo, flaps ?? _flapsTo, yoke ?? _yokeTo, slip ?? _slipTo);
            for (var i = 0; i < Math.Round(seconds * 10); i++)
            {
                _t += 0.1;
                Bank = Toward(Bank, _bankTo, rollRate * 0.1);
                Pitch = Toward(Pitch, _pitchTo, 2 * 0.1);
                Airspeed = Toward(Airspeed, _airspeedTo, speedRate * 0.1);
                Vs = Toward(Vs, _vsTo, 600 * 0.1);
                Throttle = Toward(Throttle, _throttleTo, 0.4 * 0.1);
                Flaps = Toward(Flaps, _flapsTo, 0.2 * 0.1);
                Yoke = Toward(Yoke, _yokeTo, 1);
                Slip = Toward(Slip, _slipTo, 1);
                var turn = crossed ? 0 : 1091 * Math.Tan(Bank * Math.PI / 180) / Airspeed;
                Heading = (Heading + (turn + yaw) * 0.1 + 360) % 360;
                Altitude += Vs / 600;
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, HeadingDegMag = Heading, HeadingDegTrue = Heading, AltitudeFtMsl = Altitude, BankDeg = Bank, PitchDeg = Pitch, AirspeedKt = Airspeed,
                    VerticalSpeedFpm = Vs, ThrottleRatio = Throttle, EngineRpm = 1000 + 1900 * Throttle, FlapRatio = Flaps, YokePitchRatio = Yoke, SlipDeg = Slip,
                    OnGround = false, Paused = false, SimRate = 1, AircraftIcao = "C172", HeightFtAgl = Altitude - 1000,
                });
            }

            return this;
        }

        /// <summary>Straight and level at cruise, long enough for the shared opening.</summary>
        public Air Level(double seconds = 17) => Fly(seconds, bank: 0, vs: 0, airspeed: 100);

        /// <summary>A turn at a bank through about the given change of heading, rolled out with a lead of half the bank.</summary>
        public Air Turn(double degrees, double bank = 30, double lead = 0.5)
        {
            var start = Heading;
            var sign = Math.Sign(degrees);
            Fly(2.5, bank: sign * bank);
            while (Math.Abs(Changed(start)) < Math.Abs(degrees) - bank * lead) Fly(0.1, bank: sign * bank);
            return Fly(6, bank: 0);
        }

        private double Changed(double from) => ((Heading - from) % 360 + 540) % 360 - 180;

        private static double Toward(double now, double to, double step) => Math.Abs(to - now) <= step ? to : now + Math.Sign(to - now) * step;
    }

    private static GradeResult Grade(string exercise, string part, Air air) =>
        ExerciseGrader.Grade(air.Samples, TestSyllabus.Part(exercise, part), Strictness.Standard);

    private static string Why(GradeResult grade) =>
        string.Join("; ", grade.Integrity.Issues.Concat(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status != CheckStatus.Pass).Select(c => $"{c.Id}: {c.Status} {c.Actual}")));

    private static CheckResult Check(GradeResult grade, string id) => grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == id);

    private static double Precision(string exercise, string part, GradeResult grade) =>
        PositiveRate.Grader.Precision.Of(TestSyllabus.Part(exercise, part), grade) ?? throw new Xunit.Sdk.XunitException($"The try doesn't count. {Why(grade)}");

    private static Air Rocking(double rudder)
    {
        var air = new Air().Level().Fly(4);
        foreach (var bank in new[] { 30, -30, 30, -30, 30, -30 }) air.Fly(2.2, bank: bank, slip: rudder * Math.Sign(bank), rollRate: 30);
        return air.Fly(6, bank: 0, slip: 0);
    }

    [Fact]
    public void Wing_rocking_is_scored_on_the_nose_and_the_ball()
    {
        var clean = Grade("rudder-air", "rocking", Rocking(0));
        Assert.True(clean.Passed, Why(clean));

        var late = Grade("rudder-air", "rocking", Rocking(2.5));
        Assert.Equal(CheckStatus.Fail, Check(late, "ball").Status);
        Assert.True(Precision("rudder-air", "rocking", late) < Precision("rudder-air", "rocking", clean));
    }

    private static Air Power(double yawWithPower)
    {
        var air = new Air().Level().Fly(4);
        foreach (var throttle in new[] { 0.0, 1, 0, 1 }) air.Fly(8, throttle: throttle, yaw: yawWithPower * (throttle > 0.5 ? 1 : -1));
        return air.Fly(5, throttle: 0.7);
    }

    [Fact]
    public void Power_on_a_landmark_is_scored_on_where_the_nose_stayed()
    {
        var clean = Grade("rudder-air", "power", Power(0));
        Assert.True(clean.Passed, Why(clean));
        Assert.Equal(100, Precision("rudder-air", "power", clean));

        var swinging = Grade("rudder-air", "power", Power(-1));
        Assert.Equal(CheckStatus.Fail, Check(swinging, "heading").Status);
    }

    [Fact]
    public void A_wing_held_down_with_opposite_rudder_keeps_the_nose_on_the_point()
    {
        var air = new Air().Level().Fly(4).Fly(3, bank: -10, crossed: true).Fly(12, crossed: true).Fly(3, bank: 10, crossed: true).Fly(12, crossed: true).Fly(4, bank: 0);
        var held = Grade("rudder-air", "wing-low", air);
        Assert.True(held.Passed, Why(held));
        Assert.True(Precision("rudder-air", "wing-low", held) > 95);

        // Without the opposite rudder it is a turn.
        var turning = Grade("rudder-air", "wing-low", new Air().Level().Fly(4).Fly(3, bank: -10).Fly(12).Fly(3, bank: 10).Fly(12).Fly(4, bank: 0));
        Assert.Equal(CheckStatus.Fail, Check(turning, "heading").Status);
    }

    private static Air Ladder(double overshoot)
    {
        var air = new Air().Level().Fly(4);
        var banks = new[] { 15, 30, 45, 30, 15 };
        for (var i = 0; i < banks.Length; i++)
        {
            var past = i < 3 ? overshoot : -overshoot;
            air.Fly(3, bank: -(banks[i] + past)).Fly(7, bank: -banks[i]);
        }

        return air.Fly(7, bank: 0);
    }

    [Fact]
    public void The_bank_ladder_is_scored_on_stopping_at_each_bank()
    {
        var exact = Grade("attitude-stops", "bank-ladder", Ladder(0));
        Assert.True(exact.Passed, Why(exact));
        Assert.Equal(100, Check(exact, "past-b45").Score);
        Assert.Equal(100, Check(exact, "altitude").Score);

        var hunting = Grade("attitude-stops", "bank-ladder", Ladder(8));
        Assert.Equal(CheckStatus.Fail, Check(hunting, "past-b30").Status);
        Assert.Equal(CheckStatus.Fail, Check(hunting, "past-s30").Status);
        Assert.StartsWith("8.0", Check(hunting, "past-s15").Actual, StringComparison.Ordinal);
    }

    private static Air RollOuts(double lead)
    {
        var air = new Air().Level().Fly(4);
        foreach (var degrees in new[] { -90, 90, -90, 90 }) air.Turn(degrees, lead: lead);
        return air;
    }

    [Fact]
    public void A_roll_out_is_scored_on_the_heading_once_the_wings_are_level()
    {
        // This aircraft rolls out briskly, in two seconds, so it needs less lead than half the bank that a gentler roll-out takes.
        var led = Grade("attitude-stops", "roll-out", RollOuts(0.25));
        Assert.True(led.Passed, Why(led));
        Assert.True(Precision("attitude-stops", "roll-out", led) > 85);

        // Rolled out on the heading, not before it: the turn goes on past.
        var late = Grade("attitude-stops", "roll-out", RollOuts(0));
        Assert.Equal(TaskProgress.Complete, late.Tasks[^1].Status);
        Assert.True(Precision("attitude-stops", "roll-out", late) < Precision("attitude-stops", "roll-out", led));
    }

    private static Air Attitudes(double missed)
    {
        var air = new Air().Level().Fly(10);
        for (var i = 0; i < 2; i++)
        {
            air.Fly(5, pitch: 8, vs: 800).Fly(10, pitch: 2 + missed, vs: missed * 100);
            air.Fly(5, pitch: -4, vs: -800).Fly(10, pitch: 2 - missed, vs: -missed * 100);
        }

        return air.Fly(3);
    }

    [Fact]
    public void The_level_attitude_is_measured_against_the_one_held_at_the_start()
    {
        var found = Grade("attitude-stops", "level-attitude", Attitudes(0));
        Assert.True(found.Passed, Why(found));
        Assert.True(Check(found, "pitch1").Score > 95);

        var near = Grade("attitude-stops", "level-attitude", Attitudes(2.5));
        Assert.Equal(CheckStatus.Fail, Check(near, "pitch2").Status);
        Assert.True(Precision("attitude-stops", "level-attitude", near) < Precision("attitude-stops", "level-attitude", found));
    }

    private static Air SpeedLadder(double sink)
    {
        var air = new Air().Level().Fly(10);
        foreach (var kt in new[] { 80, 65, 80, 100 }) air.Fly(4, vs: kt < air.Airspeed ? -sink : sink, airspeed: kt).Fly(8, vs: 0, airspeed: kt).Fly(10);
        return air;
    }

    [Fact]
    public void The_airspeed_ladder_is_scored_on_the_altitude_through_the_changes()
    {
        var level = Grade("speed-changes", "speed-ladder", SpeedLadder(0));
        Assert.True(level.Passed, Why(level));
        Assert.Equal(100, Check(level, "altitude").Score);

        var sinking = Grade("speed-changes", "speed-ladder", SpeedLadder(400));
        Assert.True(Check(sinking, "altitude").Score < 90);
    }

    [Fact]
    public void The_flap_ladder_goes_down_and_up_at_one_airspeed_and_altitude()
    {
        // Slow flight from the start: its own opening, then the pause.
        var air = new Air().Fly(35, airspeed: 65);
        foreach (var flaps in new[] { 0.333, 0.667, 1, 0.667, 0.333, 0 }) air.Fly(3, flaps: flaps).Fly(8);
        var ladder = Grade("speed-changes", "flap-ladder", air);
        Assert.True(ladder.Passed, Why(ladder));
        Assert.Equal(100, Check(ladder, "flap-limit").Score);
        Assert.True(Precision("speed-changes", "flap-ladder", ladder) > 95);
    }

    [Fact]
    public void Trimmed_hands_off_is_scored_on_how_little_it_wandered_and_how_soon()
    {
        var air = new Air().Level().Fly(2).Fly(8, airspeed: 80, yoke: 0.3).Fly(10, yoke: 0).Fly(22).Fly(8, airspeed: 100, yoke: -0.2).Fly(6, yoke: 0).Fly(22);
        var trimmed = Grade("speed-changes", "trim-off", air);
        Assert.True(trimmed.Passed, Why(trimmed));
        Assert.Equal(100, Check(trimmed, "quick80").Score);
        Assert.Equal(100, Check(trimmed, "speed80").Score);

        var wandering = new Air().Level().Fly(2).Fly(8, airspeed: 80, yoke: 0.3).Fly(10, yoke: 0).Fly(22, airspeed: 90, vs: 300).Fly(8, airspeed: 100, vs: 0, yoke: -0.2).Fly(6, yoke: 0).Fly(22);
        Assert.Equal(CheckStatus.Fail, Check(Grade("speed-changes", "trim-off", wandering), "speed80").Status);
    }

    [Fact]
    public void Catching_the_glide_is_timed_from_the_throttle_closing()
    {
        var quick = Grade("speed-changes", "catch-glide", new Air().Level().Fly(2, throttle: 0).Fly(30, airspeed: 68, vs: -700, speedRate: 4).Fly(10, throttle: 1, airspeed: 100, vs: 0, speedRate: 4).Fly(5));
        Assert.True(quick.Passed, Why(quick));
        Assert.True(Check(quick, "caught").Score > 90);

        var slow = Grade("speed-changes", "catch-glide", new Air().Level().Fly(2, throttle: 0).Fly(40, airspeed: 68, vs: -700, speedRate: 1).Fly(10, throttle: 1, airspeed: 100, vs: 0, speedRate: 4).Fly(5));
        Assert.Equal(CheckStatus.Fail, Check(slow, "caught").Status);
    }

    /// <summary>A climb or descent of 400 ft, leveled with a lead of the given feet; a negative lead overshoots.</summary>
    private static Air LevelOff(int sign, double lead)
    {
        var air = new Air().Level().Fly(3).Fly(8, vs: sign * 600, airspeed: sign > 0 ? 75 : 100);
        var start = air.Samples[^81].AltitudeFtMsl!.Value;
        while (sign * (air.Altitude - start) < 400 - lead) air.Fly(0.1);
        air.Fly(2, vs: 0);
        // Past it: back to the altitude, as the student would.
        while (sign * (air.Altitude - start) > 410) air.Fly(0.1, vs: -sign * 300);
        return air.Fly(6, vs: 0).Fly(12, airspeed: 100).Fly(6);
    }

    [Fact]
    public void A_level_off_led_by_a_tenth_of_the_vertical_speed_stops_on_the_altitude()
    {
        foreach (var (part, sign) in new[] { ("from-climb", 1), ("from-descent", -1) })
        {
            var led = Grade("level-offs", part, LevelOff(sign, 50));
            Assert.True(led.Passed, $"{part}: {Why(led)}");
            Assert.True(Precision("level-offs", part, led) > 80, part);

            var late = Grade("level-offs", part, LevelOff(sign, -90));
            Assert.True(Check(late, "past").Status == CheckStatus.Fail, $"{part}: {Check(late, "past").Actual}; {Why(late)}");
        }
    }

    [Fact]
    public void The_drills_of_the_air_start_from_an_established_state()
    {
        foreach (var id in new[] { "rudder-air", "attitude-stops", "speed-changes", "level-offs" })
        {
            var spec = TestSyllabus.Specs[id];
            // The flap ladder alone starts from the slow flight it is flown in.
            Assert.All(spec.Parts, p => Assert.Equal(p.Id == "flap-ladder" ? "slow-clean" : "level", p.Entry));
            Assert.Null(spec.SetUp!.Place);
        }
    }
}
