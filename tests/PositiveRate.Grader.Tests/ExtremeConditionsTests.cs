using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// The three lessons of C172 PPL: Extreme conditions (the short field, the engine failure after takeoff, the crosswind landing),
/// flown by a made-up aircraft that does what each step asks: every part must be passable as written, and fail on what it grades.
/// </summary>
public class ExtremeConditionsTests
{
    private const double KnotsToMps = 0.5144;

    /// <summary>A flight put together from stretches. It moves along the runway at its ground speed; airspeed, height, and heading change evenly over a stretch.</summary>
    private sealed class Flight
    {
        public List<TelemetrySample> Samples { get; } = [];
        private TelemetrySample _now;

        public Flight(double along, double height, double flaps) => _now = new TelemetrySample
        {
            SimTimeS = 100, AirspeedKt = 0, GroundSpeedKt = 0, VerticalSpeedFpm = 0, PitchDeg = 0, BankDeg = 0, SlipDeg = 0, HeadingDegMag = 90, HeadingDegTrue = 90,
            AltitudeFtMsl = 1000 + height, HeightFtAgl = height, HeightAboveRunwayFt = height, RunwayAlongM = along, CenterlineOffsetM = 0, ThrottleRatio = 0,
            FlapRatio = flaps, OnGround = height <= 0, NoseGearOnGround = height <= 0, LeftGearOnGround = height <= 0, RightGearOnGround = height <= 0,
            LeftBrakeRatio = 0, RightBrakeRatio = 0, LoadFactorG = 1, EngineFailed = false, EngineRpm = 2400, RunwayHeadingOffDeg = 0, RunwayDriftKt = 0,
            StallWarning = false, Paused = false, SimRate = 1,
        };

        /// <summary>One stretch: what is set holds for all of it, and the airspeed, the height, and the heading move evenly to where they are sent.</summary>
        public Flight Fly(double seconds, Func<TelemetrySample, TelemetrySample>? set = null, double? toIas = null, double? toHeight = null, double? toHeading = null)
        {
            var start = set?.Invoke(_now) ?? _now;
            var n = (int)Math.Round(seconds * 10);
            for (var i = 1; i <= n; i++)
            {
                var f = i / (double)n;
                var ias = start.AirspeedKt!.Value + ((toIas ?? start.AirspeedKt.Value) - start.AirspeedKt.Value) * f;
                var height = start.HeightFtAgl!.Value + ((toHeight ?? start.HeightFtAgl.Value) - start.HeightFtAgl.Value) * f;
                var heading = start.HeadingDegMag!.Value + ((toHeading ?? start.HeadingDegMag.Value) - start.HeadingDegMag.Value) * f;
                _now = start with
                {
                    SimTimeS = _now.SimTimeS + 0.1, AirspeedKt = ias, GroundSpeedKt = ias, HeightFtAgl = height, HeightAboveRunwayFt = height, AltitudeFtMsl = 1000 + height,
                    HeadingDegMag = (heading + 360) % 360, HeadingDegTrue = (heading + 360) % 360, RunwayAlongM = _now.RunwayAlongM + ias * KnotsToMps * 0.1,
                };
                Samples.Add(_now);
            }

            return this;
        }

        /// <summary>The same stretch repeated until the aircraft is that far along the runway.</summary>
        public Flight Until(double along, Func<TelemetrySample, TelemetrySample>? set = null)
        {
            while (_now.RunwayAlongM < along) Fly(0.5, set);
            return this;
        }
    }

    private static TelemetrySample Airborne(TelemetrySample s) => s with { OnGround = false, NoseGearOnGround = false, LeftGearOnGround = false, RightGearOnGround = false };

    private static TelemetrySample OnWheels(TelemetrySample s, bool nose = true) =>
        s with { OnGround = true, NoseGearOnGround = nose, LeftGearOnGround = true, RightGearOnGround = true, VerticalSpeedFpm = 0, HeightFtAgl = 0, HeightAboveRunwayFt = 0 };

    private static GradeResult Grade(string exercise, string part, Flight flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Extreme.Specs[exercise].ForPart(part), Strictness.Standard);

    private static string Why(GradeResult grade) => string.Join("; ",
        grade.Tasks.Where(t => t.Current is not null).Select(t => $"{t.TaskId} waits at {t.Current!.StepId}")
            .Concat(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status == CheckStatus.Fail).Select(c => $"{c.Id}: {c.Actual}")));

    private static CheckStatus Check(GradeResult grade, string id) => grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == id).Status;

    /// <summary>Full power against the brakes from the start of the runway, lift-off, the climb to 50 ft at the given airspeed, flaps up past 60, and the climb at 75.</summary>
    private static Flight ShortTakeoff(double liftOff = 51, double obstacleSpeed = 56) => new Flight(30, 0, 0.33)
        .Fly(3)
        .Fly(4, s => s with { ThrottleRatio = 1 })
        .Fly(14, s => s with { AirspeedKt = 1 }, toIas: liftOff)
        .Fly(1, s => Airborne(s) with { VerticalSpeedFpm = 400, PitchDeg = 9 }, toIas: liftOff + 2, toHeight: 6)
        .Fly(5, toIas: obstacleSpeed, toHeight: 60)
        .Fly(4, s => s with { PitchDeg = 5, VerticalSpeedFpm = 500 }, toIas: Math.Max(66, obstacleSpeed), toHeight: 120)
        .Fly(3, s => s with { FlapRatio = 0 }, toIas: 75, toHeight: 160)
        .Fly(40, s => s with { VerticalSpeedFpm = 700 }, toHeight: 620);

    [Fact]
    public void A_short_field_takeoff_at_the_books_airspeeds_passes()
    {
        var grade = Grade("short-field", "takeoff", ShortTakeoff());

        Assert.True(grade.Passed, Why(grade));
        // The distances are shown, not graded: the lift-off after about 190 m of roll.
        Assert.Equal(CheckStatus.NotChecked, Check(grade, "ground-roll"));
    }

    [Fact]
    public void A_short_field_takeoff_flown_fast_over_the_obstacle_fails_on_the_obstacle_speed()
    {
        var grade = Grade("short-field", "takeoff", ShortTakeoff(liftOff: 62, obstacleSpeed: 72));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "liftoff"));
        Assert.Equal(CheckStatus.Fail, Check(grade, "obstacle"));
        Assert.Equal(CheckStatus.Pass, Check(grade, "climb-speed"));
    }

    /// <summary>Final at the given airspeed aimed at the numbers, the power off over the threshold, a flare of the given length, the nosewheel lowered, and firm braking with the flaps up.</summary>
    private static Flight ShortLanding(double approach = 61, double flareSeconds = 3, double threshold = 40)
    {
        var flight = new Flight(-2500, 430, 1).Fly(0.1, s => Airborne(s) with { AirspeedKt = approach, ThrottleRatio = 0.3, VerticalSpeedFpm = -450, PitchDeg = -1 });
        // A straight path down to the height over the threshold.
        var perSecond = (430 - threshold) / (2500 / (approach * KnotsToMps));
        while (flight.Samples[^1].RunwayAlongM < 0) flight.Fly(0.5, toHeight: Math.Max(threshold, flight.Samples[^1].HeightFtAgl!.Value - perSecond * 0.5));
        return flight
            .Fly(flareSeconds, s => s with { ThrottleRatio = 0, VerticalSpeedFpm = -200, PitchDeg = 5 }, toIas: approach - 10, toHeight: 0.5)
            .Fly(0.4, s => OnWheels(s, nose: false))
            .Fly(1, s => OnWheels(s))
            .Fly(8, s => s with { LeftBrakeRatio = 0.8, RightBrakeRatio = 0.8, FlapRatio = 0 }, toIas: 2)
            .Fly(2);
    }

    [Fact]
    public void A_short_field_landing_on_the_numbers_from_sixty_one_knots_passes()
    {
        var grade = Grade("short-field", "landing", ShortLanding());

        Assert.True(grade.Passed, Why(grade));
    }

    /// <summary>
    /// Seen in the sim: a takeoff's last step was completed on the very sample the grade was read with, the next try was begun at that sample,
    /// and the recording graded again gave the sample to the next try: the step read "Not reached" in the debrief after "passed" had been said in flight.
    /// </summary>
    [Fact]
    public void A_try_keeps_the_sample_it_was_completed_on_when_the_recording_is_graded_again()
    {
        var spec = TestSyllabus.Extreme.Specs["short-field"];
        var samples = ShortLanding().Samples;
        var live = new GradingRun(spec.ForPart("landing"), Strictness.Standard);
        var completedOn = samples.FindIndex(s => { live.Add(s); return live.Result().Passed; });
        Assert.True(completedOn > 0);

        // The next try begins at the sample the live grade was read with, as the school begins it.
        var recording = RecordingGrader.Grade(samples, spec, Strictness.Standard, null, [new TryStart(double.MinValue, "landing"), new TryStart(samples[completedOn].SimTimeS, "landing")]);

        Assert.True(recording.Tries![0].Grade.Passed, Why(recording.Tries[0].Grade));
        Assert.Equal(samples[completedOn].SimTimeS, recording.Tries[0].EndS);
        Assert.Equal(samples[completedOn + 1].SimTimeS, recording.Tries[1].StartS);
    }

    [Fact]
    public void A_fast_approach_that_floats_past_the_numbers_fails_on_the_airspeed_and_the_point()
    {
        var grade = Grade("short-field", "landing", ShortLanding(approach: 73, flareSeconds: 8));

        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, Check(grade, "approach-held"));
        Assert.Equal(CheckStatus.Fail, Check(grade, "point"));
        Assert.Equal(CheckStatus.Pass, Check(grade, "touchdown-cl"));
    }

    /// <summary>
    /// Writes the made-up flights that pass, one file of samples each, for a temporary school to be fed with (to look at a debrief, a chart,
    /// and the replay of these lessons without a simulator). Only when DUMP_FLIGHTS names a folder. The aircraft is given a place on the
    /// earth, heading east along a runway that is not there, so the replay has a path to draw.
    /// </summary>
    [Fact]
    public void The_flights_that_pass_can_be_written_out_for_a_temporary_school()
    {
        if (Environment.GetEnvironmentVariable("DUMP_FLIGHTS") is not { Length: > 0 } folder) return;

        Directory.CreateDirectory(folder);
        var flights = new (string Name, Flight Flight)[]
        {
            ("short-field.takeoff", ShortTakeoff()), ("short-field.landing", ShortLanding(threshold: 52)),
            ("engine-failure.land-ahead", Landed(EngineStops(280).Fly(18, toHeight: 15, toHeading: 75))), ("engine-failure.turn-back", TurnBack()),
            ("crosswind-landing.moderate", Crosswind(8)),
        };
        foreach (var (name, flight) in flights)
            File.WriteAllLines(Path.Combine(folder, name + ".jsonl"), flight.Samples.Select(sample => System.Text.Json.JsonSerializer.Serialize(sample with
            {
                LatitudeDeg = 38.5, LongitudeDeg = -122.5 + sample.RunwayAlongM!.Value / 87100,
            }, ProtocolInfo.Json)));
    }

    /// <summary>The warning about turning back in a real aircraft is the turn-back part's own, to be read before that part and no other.</summary>
    [Fact]
    public void The_turn_back_carries_its_caution_and_a_caution_that_says_nothing_is_refused()
    {
        var spec = TestSyllabus.Extreme.Specs["engine-failure"];

        Assert.Contains("land ahead", spec.Parts.Single(p => p.Id == "turn-back").Caution, StringComparison.Ordinal);
        Assert.Null(spec.Parts.Single(p => p.Id == "land-ahead").Caution);
        Assert.Empty(SpecValidator.Problems(spec));
        var silent = spec with { Parts = [.. spec.Parts.Select(p => p with { Caution = " " })] };
        Assert.Contains(SpecValidator.Problems(silent), p => p.Contains("'turn-back' has a caution that says nothing", StringComparison.Ordinal));
    }

    /// <summary>
    /// Set up places the aircraft on a 3° path that crosses the threshold at about 52 ft, as a PAPI's does. Flying it is no fault: the threshold
    /// may be crossed that high, and what grades the approach is where the wheels touch. Only a threshold crossed with nothing in hand fails.
    /// </summary>
    [Fact]
    public void The_threshold_crossed_on_the_visual_glide_path_is_no_fault_and_the_touchdown_point_does_the_grading()
    {
        var onTheNumbers = Grade("short-field", "landing", ShortLanding(threshold: 52));
        Assert.True(onTheNumbers.Passed, Why(onTheNumbers));

        var long_ = Grade("short-field", "landing", ShortLanding(threshold: 52, flareSeconds: 9));
        Assert.Equal(CheckStatus.Pass, Check(long_, "thr-height"));
        Assert.Equal(CheckStatus.Fail, Check(long_, "point"));

        Assert.Equal(CheckStatus.Fail, Check(Grade("short-field", "landing", ShortLanding(threshold: 3, flareSeconds: 2)), "thr-height"));
    }

    /// <summary>The takeoff and the climb at 75 kts up to the height where the engine stops, then the nose lowered after the given seconds.</summary>
    private static Flight EngineStops(double height, double reactSeconds = 2) => new Flight(30, 0, 0)
        .Fly(3)
        .Fly(15, s => s with { ThrottleRatio = 1, AirspeedKt = 1 }, toIas: 55)
        .Fly(4, s => Airborne(s) with { VerticalSpeedFpm = 500, PitchDeg = 8 }, toIas: 75, toHeight: 40)
        .Fly((height - 40) / 12, s => s with { VerticalSpeedFpm = 720 }, toHeight: height)
        .Fly(reactSeconds, s => s with { EngineFailed = true, EngineRpm = 300, VerticalSpeedFpm = 0 }, toIas: 72)
        .Fly(3, s => s with { PitchDeg = -3, VerticalSpeedFpm = -700 }, toIas: 70);

    private static Flight Landed(Flight flight) => flight
        .Fly(2, s => s with { PitchDeg = 4, BankDeg = 0, VerticalSpeedFpm = -200 }, toIas: 55, toHeight: 0.5)
        .Fly(1, s => OnWheels(s))
        .Fly(6, s => s with { LeftBrakeRatio = 0.6, RightBrakeRatio = 0.6 }, toIas: 1)
        .Fly(3);

    [Fact]
    public void Landing_ahead_after_the_engine_stops_low_passes_with_its_checklist_left_to_the_student()
    {
        var grade = Grade("engine-failure", "land-ahead", Landed(EngineStops(280).Fly(18, toHeight: 15, toHeading: 75)));

        Assert.True(grade.Tasks.All(t => t.Current is null), Why(grade));
        Assert.DoesNotContain(grade.Tasks.SelectMany(t => t.Checks), c => c.Status == CheckStatus.Fail);
        Assert.Equal(CheckStatus.Manual, Check(grade, "checklist"));
        // The height of the failure is shown and never graded.
        Assert.Equal(CheckStatus.NotChecked, Check(grade, "failure-height"));
    }

    [Fact]
    public void Turning_away_from_the_takeoff_heading_low_down_fails_as_not_landing_ahead()
    {
        var grade = Grade("engine-failure", "land-ahead", Landed(EngineStops(280).Fly(18, s => s with { BankDeg = -40 }, toHeight: 15, toHeading: -20)));

        Assert.Equal(CheckStatus.Fail, Check(grade, "glide-heading"));
        Assert.Equal(CheckStatus.Fail, Check(grade, "glide-bank"));
        Assert.Equal(CheckStatus.Pass, Check(grade, "react"));
    }

    [Fact]
    public void Holding_the_climb_attitude_after_the_failure_fails_on_the_reaction()
    {
        var grade = Grade("engine-failure", "land-ahead", Landed(EngineStops(280, reactSeconds: 12).Fly(18, toHeight: 15)));

        Assert.Equal(CheckStatus.Fail, Check(grade, "react"));
    }

    /// <summary>The engine stops at 1,050 ft, then a left turn of 180° at 45° of bank at the given airspeed, and the glide down to a landing.</summary>
    private static Flight TurnBack(double turnSpeed = 70) => Landed(EngineStops(1050)
        .Fly(12, s => s with { BankDeg = -45, AirspeedKt = turnSpeed, VerticalSpeedFpm = -1100 }, toHeight: 830, toHeading: -90)
        .Fly(40, s => s with { BankDeg = 0, AirspeedKt = 70, VerticalSpeedFpm = -750 }, toHeight: 15));

    [Fact]
    public void The_turn_back_at_forty_five_degrees_and_seventy_knots_passes_and_shows_what_it_cost()
    {
        var grade = Grade("engine-failure", "turn-back", TurnBack());

        Assert.True(grade.Tasks.All(t => t.Current is null), Why(grade));
        Assert.DoesNotContain(grade.Tasks.SelectMany(t => t.Checks), c => c.Status == CheckStatus.Fail);
        Assert.Contains("-2", grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == "turn-cost").Actual, StringComparison.Ordinal);
    }

    [Fact]
    public void A_turn_back_flown_slow_fails_on_the_airspeed_in_the_turn()
    {
        var grade = Grade("engine-failure", "turn-back", TurnBack(turnSpeed: 57));

        Assert.Equal(CheckStatus.Fail, Check(grade, "turn-speed"));
        Assert.Equal(CheckStatus.Pass, Check(grade, "turn-bank"));
    }

    /// <summary>
    /// A landing with the wind from the left: the crab on final, the sideslip from short final with the given crab and drift left in it,
    /// the touchdown on the upwind (left) main wheel unless both come down together, and the aileron held into the wind in the rollout.
    /// </summary>
    private static Flight Crosswind(double crosswind = 8, double crabLeft = 0, double drift = 0, bool upwindFirst = true, double rollout = 0.6, bool calm = false)
    {
        TelemetrySample Wind(TelemetrySample s, double bank, double roll) => calm
            ? s with { BankDeg = -bank }
            : s with { CrosswindKt = -crosswind, BankDeg = -bank, BankIntoWindDeg = bank, RollIntoWindRatio = roll, DownwindGearOnGround = s.RightGearOnGround };

        var flight = new Flight(-3000, 520, 0.67).Fly(0.1, s => Wind(Airborne(s) with { AirspeedKt = 70, ThrottleRatio = 0.35, VerticalSpeedFpm = -400, RunwayHeadingOffDeg = -7 }, 0, 0));
        void Descend(double until, Func<TelemetrySample, TelemetrySample>? set = null)
        {
            var first = true;
            while (flight.Samples[^1].RunwayAlongM < until)
            {
                flight.Fly(0.5, first ? set : null, toHeight: Math.Max(45, flight.Samples[^1].HeightFtAgl!.Value - 5.6));
                first = false;
            }
        }

        Descend(-600);
        Descend(0, s => Wind(s with { RunwayHeadingOffDeg = -crabLeft, RunwayDriftKt = drift }, 4, 0.2));
        return flight
            .Fly(4, toIas: 62, toHeight: 10)
            .Fly(3, s => s with { ThrottleRatio = 0, PitchDeg = 5, VerticalSpeedFpm = -150 }, toIas: 55, toHeight: 0.5)
            .Fly(0.5, s => Wind(OnWheels(s, nose: false) with { RightGearOnGround = !upwindFirst }, 3, 0.3))
            .Fly(1, s => Wind(OnWheels(s, nose: false) with { RunwayDriftKt = 0 }, 0, 0.4))
            .Fly(1, s => Wind(OnWheels(s), 0, 0.5))
            .Fly(8, s => Wind(s with { LeftBrakeRatio = 0.4, RightBrakeRatio = 0.4 }, 0, rollout), toIas: 15)
            .Fly(2);
    }

    [Theory]
    [InlineData("moderate", 8)]
    [InlineData("maximum", 15)]
    [InlineData("rough", 15)]
    public void A_wing_low_landing_on_the_upwind_wheel_with_aileron_into_the_wind_passes(string part, double crosswind)
    {
        var grade = Grade("crosswind-landing", part, Crosswind(crosswind));

        Assert.True(grade.Passed, Why(grade));
        Assert.Contains(crosswind.ToString("0", System.Globalization.CultureInfo.InvariantCulture), grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == "wind").Actual, StringComparison.Ordinal);
    }

    [Fact]
    public void Touching_down_in_a_crab_fails_on_the_crab_and_nothing_else()
    {
        var grade = Grade("crosswind-landing", "moderate", Crosswind(crabLeft: 7));

        Assert.False(grade.Passed);
        Assert.Equal(["flare-aligned", "thr-aligned"], grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status == CheckStatus.Fail).Select(c => c.Id).Order());
    }

    [Fact]
    public void A_drift_of_four_knots_at_touchdown_fails_in_smooth_air_and_is_inside_the_wider_limits_of_rough_air()
    {
        Assert.Equal(CheckStatus.Fail, Check(Grade("crosswind-landing", "maximum", Crosswind(15, drift: 4)), "flare-drift"));

        var rough = Grade("crosswind-landing", "rough", Crosswind(15, drift: 4));
        Assert.True(rough.Passed, Why(rough));
    }

    [Fact]
    public void Both_main_wheels_together_or_the_aileron_let_go_in_the_rollout_fail()
    {
        Assert.Equal(CheckStatus.Fail, Check(Grade("crosswind-landing", "moderate", Crosswind(upwindFirst: false)), "upwind-first"));

        var letGo = Grade("crosswind-landing", "moderate", Crosswind(rollout: 0.1));
        Assert.Equal(CheckStatus.Fail, Check(letGo, "rollout-aileron-end"));
        Assert.Equal(CheckStatus.Pass, Check(letGo, "rollout-aileron"));
    }

    /// <summary>Flown without the wind set, the aircraft reports no side for the wind: what is judged toward the wind is left unjudged, and nothing waits for it.</summary>
    [Fact]
    public void In_calm_air_the_checks_that_need_a_wind_are_not_checked_and_the_part_can_still_be_flown()
    {
        var grade = Grade("crosswind-landing", "moderate", Crosswind(calm: true));

        Assert.True(grade.Tasks.All(t => t.Current is null), Why(grade));
        Assert.All(["thr-wing", "upwind-first", "rollout-aileron", "rollout-aileron-end"], id => Assert.Equal(CheckStatus.NotChecked, Check(grade, id)));
        Assert.Equal(CheckStatus.Pass, Check(grade, "flare-aligned"));
    }

    /// <summary>A part can be placed and given its weather apart from the rest of its exercise; one that says nothing has the exercise's.</summary>
    [Fact]
    public void A_part_names_its_own_place_and_weather_or_takes_the_exercises()
    {
        var shortField = TestSyllabus.Extreme.Specs["short-field"];
        Assert.Equal("runway", shortField.SetUpFor("takeoff")!.Place);
        Assert.Equal("final", shortField.SetUpFor("landing")!.Place);
        Assert.Equal("runway", shortField.SetUpFor(null)!.Place);

        var crosswind = TestSyllabus.Extreme.Specs["crosswind-landing"];
        Assert.Equal(new WeatherSpec(8, 0, 0, 270), crosswind.WeatherFor("moderate"));
        Assert.Equal(new WeatherSpec(15, 0, 0.025, 270), crosswind.WeatherFor("rough"));
        Assert.Equal(crosswind.Weather, crosswind.WeatherFor("no such part"));
        // An exercise flown in the weather of the day has none, whatever a part says.
        Assert.Null((crosswind with { Weather = null }).WeatherFor("rough"));
        Assert.Equal(new WeatherSpec(), TestSyllabus.Specs["takeoff"].WeatherFor("main"));
    }
}
