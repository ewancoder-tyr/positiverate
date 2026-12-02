using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// The parts of C172 IFR: Instrument flying, flown by a made-up aircraft that does exactly what each step asks:
/// each part must be passable as written, and fail on what it grades.
/// </summary>
public class InstrumentFlyingTests
{
    /// <summary>A flight put together from stretches, each a steady state held for some seconds. A bank turns it at the rate 15° gives at 100 kts.</summary>
    private sealed class Flight
    {
        private const double StandardRateBankDeg = 15;
        private const double StandardRateDegS = 3;

        public List<TelemetrySample> Samples { get; } = [];
        private double _t = 100;
        private double _altitude = 6000;
        private double _heading = 200;
        private bool _autopilot;

        public Flight Autopilot(bool on)
        {
            _autopilot = on;
            return this;
        }

        public Flight Fly(double seconds, double ias, double vs = 0, double bank = 0, double throttle = 0.7, double rpm = 2300, double flaps = 0, double pitch = 2)
        {
            for (var i = 0; i < (int)(seconds * 10); i++)
            {
                _t += 0.1;
                _altitude += vs / 600;
                _heading = (_heading + bank / StandardRateBankDeg * StandardRateDegS / 10 + 360) % 360;
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, PitchDeg = pitch, BankDeg = bank, VerticalSpeedFpm = vs, AirspeedKt = ias, AltitudeFtMsl = _altitude, HeadingDegTrue = _heading,
                    ThrottleRatio = throttle, EngineRpm = rpm, SlipDeg = 0, AutopilotServosOn = _autopilot, FlapRatio = flaps, StallWarning = false, LoadFactorG = 1, OnGround = false, Paused = false, SimRate = 1,
                });
            }
            return this;
        }

        /// <summary>Long enough for an opening state's ten seconds and the pause before the first call.</summary>
        private const double Opening = 17;

        public Flight Level(double seconds = Opening, double vs = 0) => Fly(seconds, 100, vs);
        public Flight Climb(double seconds = Opening, double bank = 0, double ias = 75) => Fly(seconds, ias, 600, bank, throttle: 1, rpm: 2500, pitch: 11);
        public Flight Descend(double seconds = Opening, double bank = 0, double vs = -500) => Fly(seconds, 95, vs, bank, rpm: 2000, pitch: 0);
        public Flight Slow(double seconds = Opening, double flaps = 0, double vs = 0) => Fly(seconds, 65, vs, rpm: flaps > 0 ? 2450 : 2000, flaps: flaps, pitch: flaps > 0 ? 2.5 : 7.5);
    }

    private static GradeResult Grade(string exercise, string part, Flight flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Instrument.Specs[exercise].ForPart(part), Strictness.Standard);

    private static GradeResult Grade(string exercise, Flight flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Instrument.Specs[exercise], Strictness.Standard);

    private static string Why(GradeResult grade) => string.Join("; ",
        grade.Tasks.Where(t => t.Current is not null).Select(t => $"{t.TaskId} waits at {t.Current!.StepId}")
            .Concat(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status == CheckStatus.Fail).Select(c => $"{c.Id}: {c.Actual}")));

    private static CheckResult Check(GradeResult grade, string id) => grade.Tasks.SelectMany(t => t.Checks).First(c => c.Id == id);

    [Fact]
    public void A_minute_held_level_passes_and_records_the_pitch_attitude()
    {
        var grade = Grade("instrument-level", new Flight().Level().Level(62));

        Assert.True(grade.Passed, Why(grade));
        Assert.Equal(CheckStatus.NotChecked, Check(grade, "level-attitude").Status);
        Assert.Contains("2", Check(grade, "level-attitude").Actual);
    }

    [Fact]
    public void A_minute_that_sinks_more_than_a_hundred_feet_fails_on_the_altitude()
    {
        var grade = Grade("instrument-level", new Flight().Level().Level(62, vs: -125));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "altitude-held").Status);
    }

    /// <summary>The heading noted, 15° of bank through 175°, then the wings leveled on the opposite heading.</summary>
    private static Flight HalfCircle(double bank, double vs = 0) => new Flight().Level().Level(4).Fly(58.5, 100, vs, bank).Level(5);

    [Theory]
    [InlineData("left", -15)]
    [InlineData("right", 15)]
    public void A_half_circle_at_fifteen_degrees_rolls_out_on_the_opposite_heading(string part, double bank)
    {
        var grade = Grade("instrument-turns", part, HalfCircle(bank));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void Rolling_in_through_the_shallow_bank_is_not_graded()
    {
        var grade = Grade("instrument-turns", "left", new Flight().Level().Level(4)
            .Fly(0.5, 100, 0, -4).Fly(0.5, 100, 0, -8).Fly(0.5, 100, 0, -12).Fly(57, 100, 0, -15).Level(5));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void Overbanking_in_the_middle_of_a_turn_fails_on_the_bank()
    {
        var grade = Grade("instrument-turns", "left", new Flight().Level().Level(4)
            .Fly(10, 100, 0, -15).Fly(15, 100, 0, -28).Fly(20.5, 100, 0, -15).Level(5));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "bank-held").Status);
        Assert.Contains("13.0", Check(grade, "bank-held").Actual);
    }

    [Fact]
    public void A_turn_the_wrong_way_never_reaches_the_roll_out()
    {
        var grade = Grade("instrument-turns", "left", HalfCircle(15));

        Assert.False(grade.Passed);
        Assert.Contains("waits at in", Why(grade));
    }

    [Fact]
    public void A_turn_that_loses_height_fails_on_the_altitude()
    {
        var grade = Grade("instrument-turns", "left", HalfCircle(-15, vs: -140));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "altitude-held").Status);
    }

    /// <summary>The altitude noted, full power, the airspeed settled, the climb held, and the level-off after so many seconds of climbing.</summary>
    private static Flight ClimbAndLevelOff(double climbSeconds, double ias = 75) => new Flight().Level().Level(4)
        .Fly(2, 90, 300, throttle: 1, rpm: 2500, pitch: 8)
        .Climb(climbSeconds, ias: ias)
        .Level(7);

    [Fact]
    public void A_climb_leveled_off_five_hundred_feet_higher_passes()
    {
        var grade = Grade("instrument-climb", "straight", ClimbAndLevelOff(48));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_climb_leveled_off_late_fails_on_the_altitude_reached()
    {
        var grade = Grade("instrument-climb", "straight", ClimbAndLevelOff(62));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "leveled").Status);
    }

    [Fact]
    public void A_climb_flown_six_knots_fast_fails_on_the_airspeed()
    {
        var grade = Grade("instrument-climb", "straight", ClimbAndLevelOff(48, ias: 81));

        Assert.False(grade.Passed);
    }

    [Fact]
    public void Climbing_turns_each_way_pass()
    {
        var grade = Grade("instrument-climb", "turning", new Flight().Climb().Climb(22, -15).Climb(4).Climb(6).Climb(22, 15).Climb(4));

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>The altitude noted, the power reduced, the rate settled, the descent held, and the level-off.</summary>
    private static Flight DescendAndLevelOff(double secondRate = -500) => new Flight().Level().Level(4)
        .Fly(2, 100, -300, rpm: 2000, pitch: 1)
        .Descend(28)
        .Descend(28, vs: secondRate)
        .Level(7);

    [Fact]
    public void A_descent_leveled_off_five_hundred_feet_lower_passes()
    {
        var grade = Grade("instrument-descent", "straight", DescendAndLevelOff());

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_descent_whose_rate_wanders_fails_on_the_steady_rate()
    {
        var grade = Grade("instrument-descent", "straight", new Flight().Level().Level(4)
            .Fly(2, 100, -300, rpm: 2000, pitch: 1)
            .Descend(30, vs: -300)
            .Descend(25, vs: -780)
            .Level(7));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "rate-steady").Status);
    }

    [Fact]
    public void Descending_turns_each_way_pass()
    {
        var grade = Grade("instrument-descent", "turning", new Flight().Descend().Descend(22, -15).Descend(4).Descend(6).Descend(22, 15).Descend(4));

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>Power off, the nose raised as the airspeed falls, power back in near 65 kts, then the 30 seconds held.</summary>
    private static Flight SlowDown(double sinkWhileSlowing) => new Flight().Level()
        .Fly(2, 92, sinkWhileSlowing, rpm: 1500, pitch: 3)
        .Fly(20, 69, sinkWhileSlowing, rpm: 1500, pitch: 6)
        .Slow(6).Slow(31);

    [Fact]
    public void Slow_flight_is_entered_and_held_with_the_altitude_kept()
    {
        var grade = Grade("instrument-slow-flight", "clean", SlowDown(0));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void Slowing_down_fails_when_height_is_lost_on_the_way()
    {
        var grade = Grade("instrument-slow-flight", "clean", SlowDown(-600));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "altitude-held").Status);
    }

    [Fact]
    public void The_flaps_go_down_in_stages_with_the_airspeed_and_altitude_kept()
    {
        var grade = Grade("instrument-slow-flight", "flaps", new Flight().Slow()
            .Slow(2, 0.33).Slow(9, 0.33)
            .Slow(2, 0.66).Slow(9, 0.66)
            .Slow(2, 1).Slow(9, 1)
            .Slow(21, 1));

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>Full power, the flaps up in stages as the airspeed builds, then cruise.</summary>
    private static Flight SpeedUp(double atFlapsTwenty) => new Flight().Slow(flaps: 1)
        .Fly(2, 66, throttle: 1, rpm: 2500, flaps: 1)
        .Fly(2, atFlapsTwenty, throttle: 1, rpm: 2500, flaps: 0.66)
        .Fly(2, 76, throttle: 1, rpm: 2500, flaps: 0.33)
        .Fly(2, 86, throttle: 1, rpm: 2500)
        .Level(5);

    [Fact]
    public void The_recovery_raises_the_flaps_in_stages_and_returns_to_cruise()
    {
        var grade = Grade("instrument-slow-flight", "recovery", SpeedUp(70));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_recovery_fails_when_the_airspeed_passes_the_flap_limit_with_flaps_twenty()
    {
        var grade = Grade("instrument-slow-flight", "recovery", SpeedUp(90));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "flap-limit").Status);
    }

    /// <summary>The bug set, the autopilot engaged and read, the bug turned 90° right at standard rate, and the new heading held.</summary>
    private static Flight BugTurn(double vsInTurn = 0) => new Flight().Level()
        .Autopilot(true).Level(4).Level(6)
        .Fly(30, 100, vsInTurn, bank: 15)
        .Level(4).Level(21);

    [Fact]
    public void The_autopilot_turns_on_the_bug_and_holds_the_new_heading()
    {
        var grade = Grade("instrument-autopilot", "heading", BugTurn());

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_turn_on_the_bug_that_loses_height_fails_on_the_altitude()
    {
        var grade = Grade("instrument-autopilot", "heading", BugTurn(vsInTurn: -250));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "altitude-turn").Status);
    }

    /// <summary>On the autopilot: the altitude noted, 1,000 ft at 500 ft/min, the level-off, and thirty seconds held at the power given.</summary>
    private static Flight AutopilotDescent(double rpmAfter = 2300) => new Flight().Autopilot(true).Level().Level(4)
        .Fly(4, 100, -500, rpm: 2000, pitch: 0)
        .Fly(116, 100, -500, rpm: 2000, pitch: 0)
        .Fly(39, 100, rpm: rpmAfter);

    [Fact]
    public void A_descent_on_the_autopilot_captures_the_selected_altitude_and_gets_cruise_power()
    {
        var grade = Grade("instrument-autopilot", "descent", AutopilotDescent());

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_level_off_with_the_power_left_back_fails_on_the_cruise_power()
    {
        var grade = Grade("instrument-autopilot", "descent", AutopilotDescent(rpmAfter: 2000));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "cruise-power").Status);
    }

    private static Flight AutopilotClimb(double ias) => new Flight().Autopilot(true).Level().Level(4)
        .Fly(4, ias, 500, throttle: 1, rpm: 2500, pitch: 7)
        .Fly(116, ias, 500, throttle: 1, rpm: 2500, pitch: 7)
        .Level(39);

    [Fact]
    public void A_climb_on_the_autopilot_above_vy_passes()
    {
        var grade = Grade("instrument-autopilot", "climb", AutopilotClimb(85));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_climb_on_the_autopilot_that_lets_the_airspeed_fall_below_vy_fails()
    {
        var grade = Grade("instrument-autopilot", "climb", AutopilotClimb(72));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "climb-speed").Status);
    }

    [Fact]
    public void The_autopilot_disconnected_and_a_minute_flown_by_hand_passes()
    {
        var grade = Grade("instrument-autopilot", "by-hand", new Flight().Autopilot(true).Level().Autopilot(false).Level(3).Level(6).Level(62));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void The_autopilot_left_on_never_reaches_the_minute_by_hand()
    {
        var grade = Grade("instrument-autopilot", "by-hand", new Flight().Autopilot(true).Level().Level(72));

        Assert.False(grade.Passed);
        Assert.Contains("waits at off", Why(grade));
    }

    /// <summary>A whole flight northbound, with a stretch for each step: takeoff, the climb, the autopilot on the course, cruise, the rest of the route, and the landing.</summary>
    private static List<TelemetrySample> IfrFlight(double cruiseDots)
    {
        var samples = new List<TelemetrySample>();
        var t = 100.0;
        var latitude = 47.0;
        void Fly(double seconds, bool ground, double gs, double agl, bool autopilot = false, double dots = 0, double centerline = 0, double brake = 0)
        {
            for (var i = 0; i < (int)(seconds * 10); i++)
            {
                t += 0.1;
                latitude += gs / 3600 / 60 / 10;
                samples.Add(new TelemetrySample
                {
                    SimTimeS = t, LatitudeDeg = latitude, LongitudeDeg = -122, OnGround = ground, GroundSpeedKt = gs, AirspeedKt = Math.Max(gs, 0), HeightFtAgl = agl,
                    HeightAboveRunwayFt = agl, AltitudeFtMsl = 500 + agl, VerticalSpeedFpm = 0, BankDeg = 0, PitchDeg = 2, HeadingDegTrue = 0, SlipDeg = 0,
                    AutopilotServosOn = autopilot, GpsCdiDots = dots, CenterlineOffsetM = centerline, ParkingBrakeRatio = brake, MixtureRatio = 1, FlapRatio = 0,
                    EngineRpm = 2300, ThrottleRatio = 0.7, StallWarning = false, LoadFactorG = 1, Paused = false, SimRate = 1,
                });
            }
        }
        Fly(20, ground: true, gs: 40, agl: 0);
        Fly(5, ground: false, gs: 70, agl: 300);
        Fly(12, ground: false, gs: 90, agl: 3000);
        Fly(12, ground: false, gs: 110, agl: 3000, autopilot: true, dots: 0.2);
        Fly(185, ground: false, gs: 110, agl: 3000, autopilot: true, dots: cruiseDots);
        Fly(700, ground: false, gs: 110, agl: 3000, autopilot: true, dots: 0.2);
        Fly(5, ground: true, gs: 20, agl: 0, centerline: 2);
        Fly(5, ground: true, gs: 0, agl: 0, centerline: 40, brake: 1);
        return samples;
    }

    private static GradeResult GradeIfrFlight(double cruiseDots) =>
        ExerciseGrader.Grade(IfrFlight(cruiseDots), TestSyllabus.Instrument.Specs["instrument-route"], Strictness.Standard);

    [Fact]
    public void An_ifr_flight_on_the_gps_and_the_autopilot_to_an_airport_thirty_miles_away_passes()
    {
        var grade = GradeIfrFlight(0.3);

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_cruise_more_than_a_dot_off_the_gps_course_fails_on_the_course()
    {
        var grade = GradeIfrFlight(1.3);

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "gps-course").Status);
    }

    /// <summary>
    /// An ILS flown inbound from level flight: the localizer comes alive and centers, the glide slope comes down from the top,
    /// and the aircraft follows it to 200 ft above the runway. Then a missed approach, or the rest of the way to a landing.
    /// </summary>
    private sealed class Ils
    {
        public List<TelemetrySample> Samples { get; } = [];
        private double _t = 100;
        private double _height = 2000;
        private double _along = -12989;

        public Ils Fly(double seconds, double ias, double vs = 0, double cdi = 0, double gs = 2.5, double flaps = 0, double throttle = 0.6, double groundSpeed = -1, bool ground = false)
        {
            var speed = groundSpeed < 0 ? ias : groundSpeed;
            for (var i = 0; i < (int)(seconds * 10); i++)
            {
                _t += 0.1;
                _height = ground ? 0 : _height + vs / 600;
                _along += speed * 0.514444 / 10;
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, PitchDeg = 2, BankDeg = 0, VerticalSpeedFpm = vs, AirspeedKt = ias, GroundSpeedKt = speed, AltitudeFtMsl = 500 + _height,
                    HeightAboveRunwayFt = _height, HeightFtAgl = _height, RunwayAlongM = _along, CenterlineOffsetM = 1, GlidepathDeg = 3, HeadingDegTrue = 320,
                    Nav1ToFrom = 1, Nav1CdiDots = cdi, Nav1GlideslopeDots = gs, FlapRatio = flaps, ThrottleRatio = throttle, EngineRpm = 2000, SlipDeg = 0,
                    OnGround = ground, StallWarning = false, LoadFactorG = 1, Paused = false, SimRate = 1,
                });
            }
            return this;
        }

        /// <summary>Level, the localizer alive and centered, the glide slope alive and intercepted, and down it to minimums with the needles where asked.</summary>
        public static Ils ToMinimums(double cdi = 0.3, double gs = 0.3) => new Ils()
            .Fly(17, 100)
            .Fly(2, 100, cdi: 1.8)
            .Fly(6, 100, cdi: 0.2)
            .Fly(2, 90, cdi: 0.2, gs: 1.5)
            .Fly(4, 90, -450, cdi: 0.2, gs: 0.2, flaps: 0.33)
            .Fly(238, 90, -450, cdi: cdi, gs: gs, flaps: 0.33);
    }

    private static GradeResult GradeIls(string part, Ils flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Instrument.Specs["instrument-ils"].ForPart(part), Strictness.Standard);

    private static Ils MissedApproach(double cdi) => Ils.ToMinimums(cdi: cdi)
        .Fly(3, 80, 100, flaps: 0.33, throttle: 1)
        .Fly(3, 75, 500, flaps: 0.33, throttle: 1)
        .Fly(10, 75, 600, throttle: 1)
        .Fly(25, 75, 600, throttle: 1)
        .Fly(50, 75, 600, throttle: 1);

    [Fact]
    public void An_ils_within_half_scale_and_a_missed_approach_at_minimums_passes()
    {
        var grade = GradeIls("missed", MissedApproach(0.3));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void An_ils_beyond_half_scale_on_the_localizer_fails_on_the_localizer()
    {
        var grade = GradeIls("missed", MissedApproach(1.5));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "localizer").Status);
    }

    private static Ils Landing(double gs) => Ils.ToMinimums(gs: gs)
        .Fly(2, 90, -450, cdi: 0.1, gs: 0.1, flaps: 1)
        .Fly(11, 61, -750, cdi: 0, gs: 0, flaps: 1, throttle: 0.2)
        .Fly(1, 58, flaps: 1, throttle: 0, ground: true)
        .Fly(5, 30, flaps: 1, throttle: 0, ground: true)
        .Fly(3, 10, flaps: 1, throttle: 0, ground: true);

    [Fact]
    public void An_ils_within_half_scale_to_a_landing_passes()
    {
        var grade = GradeIls("land", Landing(0.3));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void An_ils_beyond_half_scale_on_the_glideslope_fails_on_the_glideslope()
    {
        var grade = GradeIls("land", Landing(1.5));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "glideslope").Status);
    }

    /// <summary>
    /// A flight around a VOR, put together from stretches. Each stretch holds the state given and moves the rest on:
    /// the distance from the VOR at the rate given, the height at the vertical speed, the heading at the bank's standard rate,
    /// and on the final approach the place along the runway, from which the path angle to the runway is worked out.
    /// </summary>
    private sealed class Procedure
    {
        public List<TelemetrySample> Samples { get; } = [];
        private double _t = 100;
        private double _height = 3000;
        private double _heading = 200;
        private double _dme = 12;
        private double? _along;

        public double Ias { get; set; } = 100;
        public double Vs { get; set; }
        public double Bank { get; set; }
        public double Cdi { get; set; }
        public double Gps { get; set; }
        public double? GpsGlidepath { get; set; }
        public int ToFrom { get; set; } = 1;
        public double DmeRate { get; set; } = -100 / 3600.0;
        public double Flaps { get; set; }
        public double Throttle { get; set; } = 0.7;
        public bool Ground { get; set; }

        /// <summary>From here on the aircraft is on the final approach, this many metres before the runway's threshold.</summary>
        public Procedure Final(double alongM)
        {
            _along = alongM;
            return this;
        }

        public Procedure Fly(double seconds, Action<Procedure>? set = null)
        {
            set?.Invoke(this);
            for (var i = 0; i < (int)(seconds * 10); i++)
            {
                _t += 0.1;
                _height = Ground ? 0 : _height + Vs / 600;
                _heading = (_heading + Bank / 15 * 3 / 10 + 360) % 360;
                _dme = Math.Max(0.5, _dme + DmeRate / 10);
                if (_along is { } along) _along = along + Ias * 0.514444 / 10;
                double? path = _along is { } a && 305 - a > 50 && _height > 0 ? double.RadiansToDegrees(Math.Atan2(_height * 0.3048, 305 - a)) : null;
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, PitchDeg = 2, BankDeg = Bank, VerticalSpeedFpm = Vs, AirspeedKt = Ias, GroundSpeedKt = Ias, AltitudeFtMsl = 100 + _height,
                    HeightAboveRunwayFt = _height, HeightFtAgl = _height, RunwayAlongM = _along ?? -30000, CenterlineOffsetM = 1, GlidepathDeg = path,
                    HeadingDegMag = _heading, HeadingDegTrue = _heading, Nav1ToFrom = ToFrom, Nav1CdiDots = Cdi, Nav1DmeNm = _dme, GpsCdiDots = Gps, GpsGlidepathDots = GpsGlidepath, RunwayHeadingOffDeg = 0,
                    FlapRatio = Flaps, ThrottleRatio = Throttle, EngineRpm = 2300, SlipDeg = 0, OnGround = Ground, StallWarning = false, LoadFactorG = 1,
                    Paused = false, SimRate = 1,
                });
            }
            return this;
        }

        public double Dme => _dme;
    }

    private static GradeResult Grade(string exercise, string part, Procedure flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Instrument.Specs[exercise].ForPart(part), Strictness.Standard);

    /// <summary>
    /// Level toward the VOR with a TO flag, over it, a direct entry onto the base turn's outbound course and down 1,200 ft on it,
    /// the turn inbound, and established inbound at 1,800 ft, level until the 3° path to the runway, then down it to minimums.
    /// With <paramref name="dive"/>, the descent is dive and drive instead: 1,000 ft/min to 600 ft, and level there.
    /// </summary>
    private static Procedure VorToMinimums(double cdi = 0.3, bool dive = false)
    {
        var flight = new Procedure().Fly(17);
        while (flight.Dme > 1.2) flight.Fly(1);
        flight
            .Fly(60, f => { f.ToFrom = 2; f.DmeRate = 100 / 3600.0; f.Cdi = 0.2; })
            .Fly(100, f => { f.Cdi = cdi; f.Vs = -720; })
            .Fly(5, f => { f.Vs = 0; f.Bank = 15; f.DmeRate = 0; })
            .Fly(55, f => f.Cdi = 2.5)
            .Fly(10, f => { f.Bank = 0; f.ToFrom = 1; f.Cdi = 0.2; f.DmeRate = -90 / 3600.0; f.Ias = 90; f.Flaps = 0.33; })
            .Final(-11090)
            .Fly(20, f => f.Cdi = cdi);
        return dive
            ? flight.Fly(72, f => f.Vs = -1000).Fly(60, f => f.Vs = 0).Fly(10, f => f.Vs = -400)
            : flight.Fly(158, f => f.Vs = -477);
    }

    private static Procedure VorMissed(double cdi = 0.3, bool dive = false) => VorToMinimums(cdi, dive)
        .Fly(3, f => { f.Ias = 80; f.Vs = 100; f.Throttle = 1; })
        .Fly(3, f => { f.Ias = 75; f.Vs = 500; })
        .Fly(5, f => { f.Vs = 600; f.Flaps = 0; })
        .Fly(60, f => f.Vs = 600);

    [Fact]
    public void A_vor_approach_within_half_scale_on_a_continuous_descent_and_a_missed_approach_passes()
    {
        var grade = Grade("instrument-vor", "missed", VorMissed());

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_vor_approach_beyond_half_scale_fails_on_the_course()
    {
        var grade = Grade("instrument-vor", "missed", VorMissed(cdi: 1.5));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "final-course").Status);
        Assert.Equal(CheckStatus.Fail, Check(grade, "outbound-course").Status);
    }

    [Fact]
    public void Dive_and_drive_fails_on_the_path()
    {
        var grade = Grade("instrument-vor", "missed", VorMissed(dive: true));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "path").Status);
    }

    [Fact]
    public void A_vor_approach_to_a_landing_passes()
    {
        var flight = VorToMinimums()
            .Fly(67, f => { f.Ias = 70; f.Vs = -370; f.Flaps = 1; f.Throttle = 0.3; })
            .Fly(14, f => { f.Ias = 61; f.Vs = -385; f.Cdi = 0; })
            .Fly(1, f => { f.Ias = 58; f.Vs = 0; f.Ground = true; f.Throttle = 0; })
            .Fly(5, f => f.Ias = 30)
            .Fly(3, f => f.Ias = 10);

        var grade = Grade("instrument-vor", "land", flight);

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>
    /// Direct to the initial fix on the GPS, a turn onto the next leg and down 1,200 ft along it, established on the final course
    /// at 1,800 ft, level to the final approach fix, then down the 3° path to minimums with the needle at <paramref name="gps"/>.
    /// With <paramref name="dive"/>, the descent is dive and drive instead: 1,000 ft/min to 600 ft, and level there.
    /// </summary>
    private static Procedure RnavToMinimums(double gps = 0.3, bool dive = false)
    {
        var flight = new Procedure { Gps = 0.2 }.Fly(17).Fly(12)
            .Fly(30, f => { f.Bank = 15; f.Gps = 0.4; })
            .Fly(120, f => { f.Bank = 0; f.Gps = 0.2; f.Vs = -600; })
            .Final(-11090)
            .Fly(20, f => { f.Vs = 0; f.Ias = 90; f.Flaps = 0.33; })
            .Fly(0, f => f.Gps = gps);
        return dive
            ? flight.Fly(72, f => f.Vs = -1000).Fly(60, f => f.Vs = 0).Fly(10, f => f.Vs = -400)
            : flight.Fly(158, f => f.Vs = -477);
    }

    private static Procedure RnavMissed(double gps = 0.3, bool dive = false) => RnavToMinimums(gps, dive)
        .Fly(3, f => { f.Ias = 80; f.Vs = 100; f.Throttle = 1; })
        .Fly(3, f => { f.Ias = 75; f.Vs = 500; })
        .Fly(5, f => { f.Vs = 600; f.Flaps = 0; })
        .Fly(60, f => f.Vs = 600);

    [Fact]
    public void An_rnav_approach_within_half_scale_on_a_continuous_descent_and_a_missed_approach_passes()
    {
        var grade = Grade("instrument-rnav", "missed", RnavMissed());

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void An_rnav_approach_beyond_half_scale_on_the_final_course_fails_on_the_course()
    {
        var grade = Grade("instrument-rnav", "missed", RnavMissed(gps: 1.5));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "final-course").Status);
        Assert.Equal(CheckStatus.Pass, Check(grade, "legs-course").Status);
    }

    [Fact]
    public void An_rnav_approach_flown_dive_and_drive_fails_on_the_path()
    {
        var grade = Grade("instrument-rnav", "missed", RnavMissed(dive: true));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "path").Status);
    }

    [Fact]
    public void An_rnav_approach_to_a_landing_passes()
    {
        var flight = RnavToMinimums()
            .Fly(67, f => { f.Ias = 70; f.Vs = -370; f.Flaps = 1; f.Throttle = 0.3; })
            .Fly(14, f => { f.Ias = 61; f.Vs = -385; f.Gps = 0; })
            .Fly(1, f => { f.Ias = 58; f.Vs = 0; f.Ground = true; f.Throttle = 0; })
            .Fly(5, f => f.Ias = 30)
            .Fly(3, f => f.Ias = 10);

        var grade = Grade("instrument-rnav", "land", flight);

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>
    /// Direct to the initial fix on the GPS, down a leg to 1,800 ft and established on the final course below the glidepath, level with
    /// the glidepath alive above, then the capture, and down to 250 ft with its needle at <paramref name="glidepath"/> after the first 30 s.
    /// With <paramref name="fromAbove"/>, the leg ends 800 ft higher, above the glidepath, and the aircraft dives to catch it.
    /// </summary>
    private static Procedure LpvToMinimums(double glidepath = 0.3, bool fromAbove = false)
    {
        var flight = new Procedure { Gps = 0.2 }.Fly(17).Fly(12)
            .Fly(30, f => { f.Bank = 15; f.Gps = 0.4; })
            .Fly(120, f => { f.Bank = 0; f.Gps = 0.2; f.Vs = fromAbove ? -200 : -600; })
            .Final(-11090)
            .Fly(20, f => { f.Vs = 0; f.Ias = 90; f.Flaps = 0.33; f.GpsGlidepath = 1.8; });
        if (fromAbove) flight.Fly(60, f => f.Vs = -1300);
        return flight
            .Fly(30, f => { f.Vs = -477; f.GpsGlidepath = 0.2; })
            .Fly(fromAbove ? 87 : 165, f => f.GpsGlidepath = glidepath);
    }

    private static Procedure LpvMissed(double glidepath = 0.3, bool fromAbove = false) => LpvToMinimums(glidepath, fromAbove)
        .Fly(3, f => { f.Ias = 80; f.Vs = 100; f.Throttle = 1; })
        .Fly(3, f => { f.Ias = 75; f.Vs = 500; })
        .Fly(5, f => { f.Vs = 600; f.Flaps = 0; })
        .Fly(90, f => f.Vs = 600);

    [Fact]
    public void An_lpv_approach_within_half_scale_and_a_missed_approach_passes()
    {
        var grade = Grade("instrument-lpv", "missed", LpvMissed());

        Assert.True(grade.Passed, Why(grade));
        Assert.Equal(CheckStatus.Pass, Check(grade, "from-below").Status);
        Assert.Equal(CheckStatus.Pass, Check(grade, "glidepath").Status);
    }

    [Fact]
    public void An_lpv_approach_beyond_half_scale_on_the_glidepath_fails_on_the_glidepath()
    {
        var grade = Grade("instrument-lpv", "missed", LpvMissed(glidepath: 1.5));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "glidepath").Status);
        Assert.Equal(CheckStatus.Pass, Check(grade, "final-course").Status);
    }

    [Fact]
    public void An_lpv_glidepath_captured_from_above_fails()
    {
        var grade = Grade("instrument-lpv", "missed", LpvMissed(fromAbove: true));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "from-below").Status);
    }

    [Fact]
    public void An_lpv_approach_to_a_landing_passes()
    {
        var flight = LpvToMinimums()
            .Fly(25, f => { f.Ias = 70; f.Vs = -400; f.Flaps = 1; f.Throttle = 0.3; })
            .Fly(8, f => { f.Ias = 61; f.Vs = -385; f.Gps = 0; f.GpsGlidepath = 0; })
            .Fly(1, f => { f.Ias = 58; f.Vs = 0; f.Ground = true; f.Throttle = 0; })
            .Fly(5, f => f.Ias = 30)
            .Fly(3, f => f.Ias = 10);

        var grade = Grade("instrument-lpv", "land", flight);

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>
    /// Toward the VOR from the side the entry asks for, over it, the entry's turns at standard rate, and the hold once around:
    /// a turn of 180° to the right, a minute outbound, 180° to the right inbound, and over the VOR again.
    /// </summary>
    private static Procedure Hold(string entry, double altitudeDrift = 0)
    {
        var arriving = entry == "direct" ? 1 : 2;
        var passed = entry == "direct" ? 2 : 1;
        var flight = new Procedure()
            .Fly(17, f => { f.ToFrom = arriving; f.DmeRate = -1.5 / 60; })
            .Fly(30, f => f.Vs = altitudeDrift);
        while (flight.Dme > 1.3) flight.Fly(1);
        flight.Fly(10, f => { f.ToFrom = passed; f.DmeRate = 1.5 / 60; });
        flight = entry switch
        {
            "direct" => flight
                .Fly(60, f => f.Bank = 15)
                .Fly(60, f => f.Bank = 0)
                .Fly(60, f => { f.Bank = 15; f.DmeRate = -1.5 / 60; })
                .Fly(20, f => { f.Bank = 0; f.ToFrom = 1; f.Cdi = 0.2; }),
            "parallel" => flight
                .Fly(60, f => f.Bank = 0)
                .Fly(75, f => f.Bank = -15)
                .Fly(15, f => { f.Bank = 0; f.DmeRate = -1.5 / 60; }),
            _ => flight
                .Fly(60, f => f.Bank = 0)
                .Fly(70, f => f.Bank = 15)
                .Fly(20, f => { f.Bank = 0; f.ToFrom = 1; f.Cdi = 0.2; f.DmeRate = -1.5 / 60; }),
        };
        while (flight.Dme > 1.2) flight.Fly(1);
        flight
            .Fly(10, f => { f.ToFrom = 2; f.DmeRate = 1.5 / 60; })
            .Fly(60, f => f.Bank = 15)
            .Fly(60, f => f.Bank = 0)
            .Fly(60, f => { f.Bank = 15; f.DmeRate = -1.5 / 60; })
            .Fly(20, f => { f.Bank = 0; f.ToFrom = 1; f.Cdi = 0.2; });
        while (flight.Dme > 1.2) flight.Fly(1);
        return flight.Fly(10, f => f.ToFrom = 2);
    }

    [Theory]
    [InlineData("direct")]
    [InlineData("parallel")]
    [InlineData("teardrop")]
    public void Each_holding_entry_flown_as_asked_passes(string entry)
    {
        var grade = Grade("instrument-hold", entry, Hold(entry));

        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void A_parallel_entry_that_turns_right_after_the_first_minute_never_gets_to_the_hold()
    {
        var flight = new Procedure().Fly(17, f => { f.ToFrom = 2; f.DmeRate = -1.5 / 60; });
        while (flight.Dme > 1.3) flight.Fly(1);
        flight
            .Fly(10, f => { f.ToFrom = 1; f.DmeRate = 1.5 / 60; })
            .Fly(60)
            .Fly(75, f => f.Bank = 15)
            .Fly(60, f => f.Bank = 0);

        var grade = Grade("instrument-hold", "parallel", flight);

        Assert.False(grade.Passed);
        Assert.Equal("out", grade.Tasks.Single(t => t.TaskId == "parallel").Current?.StepId);
    }

    [Fact]
    public void A_hold_that_loses_altitude_fails_on_the_altitude()
    {
        var grade = Grade("instrument-hold", "direct", Hold("direct", altitudeDrift: -300));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "altitude").Status);
    }
}
