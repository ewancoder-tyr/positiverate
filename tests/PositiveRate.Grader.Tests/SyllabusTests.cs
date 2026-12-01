using System.Text.Json;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

public class SyllabusTests
{
    private static readonly IReadOnlyDictionary<string, ExerciseSpec> Specs = TestSyllabus.Specs;

    private static TelemetrySample At(double t, double pitch = 2, double bank = 0, double vs = 0, double? throttle = 0.7, double? stall = null) => new()
    {
        SimTimeS = t, PitchDeg = pitch, BankDeg = bank, VerticalSpeedFpm = vs, AirspeedKt = 105, AltitudeFtMsl = 3000, HeadingDegTrue = 90,
        ThrottleRatio = throttle, SlipDeg = 0, OnGround = false, Paused = false, SimRate = 1, StallWarning = stall is null ? null : stall != 0,
    };

    private static List<TelemetrySample> Flight(double seconds) =>
        Enumerable.Range(0, (int)(seconds * 10)).Select(i => At(100 + i * 0.1)).ToList();

    [Fact]
    public void Every_exercise_grades_without_error_and_has_something_to_say()
    {
        var samples = Flight(40);
        foreach (var spec in TestSyllabus.Units)
        {
            var grade = ExerciseGrader.Grade(samples, spec, Strictness.Standard);
            Assert.Equal(spec.ExerciseId, grade.ExerciseId);
            Assert.All(spec.Tasks, t => Assert.NotEmpty(t.Guide));
        }
    }

    [Fact]
    public void Straight_and_level_passes_when_held()
    {
        var grade = ExerciseGrader.Grade(Flight(50), Specs["straight-level"], Strictness.Standard);

        Assert.True(grade.Passed, JsonSerializer.Serialize(grade));
        Assert.Equal(["level"], grade.Tasks[0].Milestones);
        Assert.Equal(["hold"], grade.Tasks[1].Milestones);
    }

    [Fact]
    public void Steps_are_only_done_in_order_and_an_early_stop_leaves_the_rest_unreached()
    {
        var grade = ExerciseGrader.Grade(Flight(20), Specs["straight-level"], Strictness.Standard);
        var task = grade.Tasks[1];

        Assert.Equal(TaskProgress.Complete, grade.Tasks[0].Status);
        Assert.Equal(TaskProgress.Unfinished, task.Status);
        Assert.Empty(task.Milestones);
        Assert.Equal(CheckStatus.Fail, task.Checks.Single(c => c.Id == "hold").Status);
    }

    [Fact]
    public void A_field_the_aircraft_cannot_report_does_not_strand_the_student()
    {
        var samples = Flight(20).Select(s => s with { ThrottleRatio = null, StallWarning = null }).ToList();

        var grade = ExerciseGrader.Grade(samples, TestSyllabus.Part("stall-recovery", "stall"), Strictness.Standard);

        Assert.Contains("warning", grade.Tasks[^1].Milestones);
    }

    [Fact]
    public void Being_on_the_ground_is_allowed_only_where_the_exercise_expects_it()
    {
        var samples = Flight(5).Select(s => s with { OnGround = true }).ToList();

        Assert.True(ExerciseGrader.Grade(samples, Specs["takeoff"], Strictness.Standard).Integrity.Valid);
        Assert.False(ExerciseGrader.Grade(samples, Specs["climb"], Strictness.Standard).Integrity.Valid);
    }

    [Fact]
    public void A_recording_may_begin_before_the_takeoff_but_not_come_back_down()
    {
        var air = Flight(10);
        var takeoffFirst = air.Select((s, i) => i < 30 ? s with { OnGround = true } : s).ToList();
        var touchdown = air.Select((s, i) => i is >= 50 and < 60 ? s with { OnGround = true } : s).ToList();

        Assert.True(ExerciseGrader.Grade(takeoffFirst, Specs["climb"], Strictness.Standard).Integrity.Valid);
        var landed = ExerciseGrader.Grade(touchdown, Specs["climb"], Strictness.Standard).Integrity;
        Assert.False(landed.Valid);
        Assert.Contains(landed.Issues, issue => issue.Contains("came back to the ground"));
    }
}

public class RunwayPromptTests
{
    private static ExerciseSpec Load(string name) => TestSyllabus.Specs[name];

    private static TelemetrySample At(double t, double along, double offset, double height, double? flaps = 1, double speed = 70) => new()
    {
        SimTimeS = t, PitchDeg = 0, BankDeg = 0, VerticalSpeedFpm = -400, AirspeedKt = speed, AltitudeFtMsl = 2000, HeightFtAgl = height,
        HeightAboveRunwayFt = height, FlapRatio = flaps, RunwayAlongM = along, CenterlineOffsetM = offset, GlidepathDeg = 3, ThrottleRatio = 0.25,
        OnGround = false, Paused = false, SimRate = 1,
    };

    private static List<TelemetrySample> Hold(double from, int seconds, double along, double offset, double height, double speed = 70) =>
        Enumerable.Range(0, seconds * 10).Select(i => At(from + i * 0.1, along, offset, height, speed: speed)).ToList();

    private static IReadOnlyList<string> Milestones(string exercise, IReadOnlyList<TelemetrySample> samples) =>
        ExerciseGrader.Grade(samples, Load(exercise), Strictness.Standard).Tasks[0].Milestones;

    [Fact]
    public void The_threshold_call_waits_for_the_threshold()
    {
        // A stable final, then short final slowed to 61 kts and held, which comes before the threshold.
        List<TelemetrySample> far = [.. Hold(100, 15, -3000, 0, 800), .. Hold(115, 6, -800, 0, 140, speed: 61)];

        Assert.DoesNotContain("ann:thr", Milestones("landing", far));
        Assert.Contains("ann:thr", Milestones("landing", [.. far, .. Hold(121, 2, -150, 0, 60, speed: 61)]));
    }

    [Fact]
    public void The_go_around_call_waits_for_the_end_of_the_approach()
    {
        var far = Hold(100, 15, -2500, 0, 450);

        Assert.DoesNotContain("approach", Milestones("go-around", far));
        Assert.Contains("approach", Milestones("go-around", [.. far, .. Hold(115, 3, -700, 0, 200)]));
    }

    [Theory]
    [InlineData(-300, 1200, false)]
    [InlineData(-1000, 1200, false)]
    [InlineData(-1200, 1200, true)]
    public void The_45_degree_line_is_measured_from_the_threshold(double along, double offset, bool expected)
    {
        var condition = new Past45Condition { Field = TelemetryField.Get("runwayAlongM"), Value = 0.9, Other = TelemetryField.Get("centerlineOffsetM") };
        var step = new StepSpec { Id = "h45", Text = "Turn base", Conditions = [], HoldSeconds = 0.1, Announce = [condition] };
        var task = Load("landing").Tasks[0] with { Pattern = new SequencePattern { Steps = [step] }, Checks = [], Guide = [new GuideStep("start", "Fly the pattern.")] };
        var spec = Load("landing") with { Tasks = [task] };

        var milestones = ExerciseGrader.Grade(Hold(100, 2, along, offset, 1000), spec, Strictness.Standard).Tasks[0].Milestones;

        Assert.Equal(expected, milestones.Contains("ann:h45"));
    }
}

public class SkipStepTests
{
    private static readonly ExerciseSpec Spec = Load();

    private static ExerciseSpec Load() => TestSyllabus.Specs["straight-level"];

    // Bank too steep for "level" to ever be detected.
    private static List<TelemetrySample> Banked(int seconds) =>
        Enumerable.Range(0, seconds * 10).Select(i => new TelemetrySample
        {
            SimTimeS = 100 + i * 0.1, PitchDeg = 2, BankDeg = i > 40 * 10 ? 0 : 20, VerticalSpeedFpm = 0, AirspeedKt = 105, AltitudeFtMsl = 3000, HeadingDegTrue = 90,
            OnGround = false, Paused = false, SimRate = 1,
        }).ToList();

    [Fact]
    public void A_skipped_step_moves_on_and_is_recorded_as_skipped()
    {
        var grade = ExerciseGrader.Grade(Banked(20), Spec, Strictness.Standard, [new StepSkip("establish", "level", 105)]);
        var step = grade.Tasks[0].Checks.Single(c => c.Id == "level");

        Assert.Contains("level", grade.Tasks[0].Milestones);
        Assert.Equal(CheckStatus.NotChecked, step.Status);
        Assert.Null(step.Score);
        Assert.StartsWith("Skipped by you", step.Actual);
    }

    [Fact]
    public void Without_a_skip_the_step_stays_put()
    {
        Assert.Empty(ExerciseGrader.Grade(Banked(20), Spec, Strictness.Standard).Tasks[0].Milestones);
    }
}

public class MeasuredWindowTests
{
    private static ExerciseSpec Load() => TestSyllabus.Specs["landing"];

    private static TelemetrySample At(double t, double offset, double along, double height, double speed) => new()
    {
        SimTimeS = t, PitchDeg = 0, BankDeg = 0, VerticalSpeedFpm = -400, AirspeedKt = speed, AltitudeFtMsl = 2000, HeightFtAgl = height,
        HeightAboveRunwayFt = height, FlapRatio = 1, RunwayAlongM = along, CenterlineOffsetM = offset, GlidepathDeg = 3, ThrottleRatio = 0.25,
        OnGround = false, Paused = false, SimRate = 1,
    };

    [Fact]
    public void Time_spent_getting_onto_final_is_not_graded_as_final()
    {
        // Far from the runway and fast, then a stable final down to short final.
        var downwind = Enumerable.Range(0, 300).Select(i => At(100 + i * 0.1, 2000, 1000, 900, 95));
        var final = Enumerable.Range(0, 500).Select(i => At(130 + i * 0.1, 5, -2000 + i * 3.5, 300, 70));

        var checks = ExerciseGrader.Grade([.. downwind, .. final], Load(), Strictness.Standard).Tasks[0].Checks;

        Assert.Equal(CheckStatus.Pass, checks.Single(c => c.Id == "final").Status);
        Assert.Equal(CheckStatus.Pass, checks.Single(c => c.Id == "final-cl").Status);
        Assert.Equal(CheckStatus.Pass, checks.Single(c => c.Id == "speed").Status);
    }

    [Fact]
    public void A_final_flown_anywhere_in_the_POH_range_down_to_sixty_passes_at_every_level()
    {
        // The POH's normal approach is 60 to 70 KIAS with flaps 30°: settling on 61 to 64 well before short final is sound.
        var final = Enumerable.Range(0, 500).Select(i => At(130 + i * 0.1, 5, -2000 + i * 3.5, 300, -2000 + i * 3.5 < -1700 ? 70 : 63.5));

        foreach (var level in Enumerable.Range(1, Strictness.TopLevel))
            Assert.Equal(CheckStatus.Pass, ExerciseGrader.Grade([.. final], Load(), Strictness.Standard with { Level = level }).Tasks[0].Checks.Single(c => c.Id == "speed").Status);
        Assert.Equal(CheckStatus.Fail, ExerciseGrader.Grade([.. final.Select(s => s with { AirspeedKt = 59 })], Load(), Strictness.Standard).Tasks[0].Checks.Single(c => c.Id == "speed").Status);
    }

    [Fact]
    public void Wandering_off_the_centerline_on_final_restarts_the_stable_stretch()
    {
        var unstable = Enumerable.Range(0, 100).Select(i => At(100 + i * 0.1, 200, -1500 + i * 3.5, 400, 70));

        var task = ExerciseGrader.Grade([.. unstable], Load(), Strictness.Standard).Tasks[0];

        Assert.DoesNotContain("final", task.Milestones);
    }
}

public class PatternStartTests
{
    private static ExerciseSpec Load(string name) => TestSyllabus.Specs[name];

    [Theory]
    [InlineData("traffic-pattern")]
    [InlineData("solo-check")]
    public void Starting_in_the_air_does_not_tick_the_departure_steps(string exercise)
    {
        var samples = Enumerable.Range(0, 300).Select(i => new TelemetrySample
        {
            SimTimeS = 100 + i * 0.1, PitchDeg = 0, BankDeg = 20, VerticalSpeedFpm = 0, AirspeedKt = 90, AltitudeFtMsl = 2400, HeightFtAgl = 1000,
            HeightAboveRunwayFt = 1000, FlapRatio = 0, RunwayAlongM = 500, CenterlineOffsetM = 1000, OnGround = false, Paused = false, SimRate = 1,
        }).ToList();

        Assert.Empty(ExerciseGrader.Grade(samples, Load(exercise), Strictness.Standard).Tasks[0].Milestones);
    }
}

/// <summary>"Establish straight and level" waits until the aircraft really is established, and passive steps stay up long enough to watch.</summary>
public class EstablishedLevelTests
{
    private static ExerciseSpec Load(string name) => TestSyllabus.Specs[name];

    private static List<TelemetrySample> Fly(double from, double seconds, Func<double, double> pitch, Func<double, double> speed, Func<double, double> vs, double bank = 0) =>
        Enumerable.Range(0, (int)(seconds * 10)).Select(i =>
        {
            var t = i * 0.1;
            return new TelemetrySample
            {
                SimTimeS = from + t, PitchDeg = pitch(t), BankDeg = bank, VerticalSpeedFpm = vs(t), AirspeedKt = speed(t), AltitudeFtMsl = 3000, HeadingDegTrue = 90,
                ThrottleRatio = 0.7, SlipDeg = 0, OnGround = false, Paused = false, SimRate = 1,
            };
        }).ToList();

    private static List<TelemetrySample> Level(double from, double seconds) => Fly(from, seconds, _ => 2, _ => 105, _ => 0);

    private static TaskResult Grade(string exercise, List<TelemetrySample> samples) =>
        ExerciseGrader.Grade(samples, Load(exercise), Strictness.Standard).Tasks[0];

    [Fact]
    public void A_pitch_that_keeps_wandering_never_counts_as_established()
    {
        // Within every limit at each moment, but the nose porpoises by 4° every few seconds.
        var task = Grade("straight-level", Fly(100, 40, t => 2 + 2 * Math.Sin(t), _ => 105, _ => 0));

        Assert.DoesNotContain("level", task.Milestones);
        Assert.Equal("level", task.Current!.StepId);
        Assert.Contains(task.Current.Goals, g => g.Field == "pitchDeg" && g.Op == "steady");
    }

    [Fact]
    public void Too_slow_for_cruise_is_not_established_and_says_why()
    {
        var task = Grade("straight-level", Fly(100, 30, _ => 4, _ => 80, _ => 0));

        Assert.DoesNotContain("level", task.Milestones);
        Assert.False(task.Current!.Goals.Single(g => g.Field == "airspeedKt" && g.Op == "near").Met);
        Assert.Equal(80, task.Current.Goals.Single(g => g.Field == "airspeedKt" && g.Op == "near").Actual);
    }

    [Fact]
    public void Level_needs_ten_seconds_after_settling_down()
    {
        // After a teleport: climbing and slowing for 15 s, then settled.
        List<TelemetrySample> samples = [.. Fly(100, 15, _ => 6, t => 115 - t, _ => 600), .. Level(115, 9)];
        Assert.DoesNotContain("level", Grade("straight-level", samples).Milestones);

        samples.AddRange(Level(124, 2));
        var task = Grade("straight-level", samples);
        Assert.Contains("level", task.Milestones);
    }

    [Fact]
    public void An_observation_stays_up_even_when_seen_at_once()
    {
        var spec = TestSyllabus.Part("power", "pitch");
        // Level, then more power, and the nose rises at once.
        List<TelemetrySample> samples = [.. Level(100, 16), .. Fly(116, 3, _ => 2, _ => 105, _ => 0), .. Fly(119, 4, _ => 4, _ => 105, _ => 0)];
        for (var i = 0; i < samples.Count; i++) if (samples[i].SimTimeS >= 116) samples[i] = samples[i] with { ThrottleRatio = 0.9 };
        var early = ExerciseGrader.Grade(samples, spec, Strictness.Standard).Tasks[^1];
        Assert.Contains("more", early.Milestones);
        Assert.DoesNotContain("up", early.Milestones);
        Assert.Equal("up", early.Current!.StepId);

        samples.AddRange(Fly(123, 8, _ => 4, _ => 105, _ => 0).Select(s => s with { ThrottleRatio = 0.9 }));
        Assert.Contains("up", ExerciseGrader.Grade(samples, spec, Strictness.Standard).Tasks[^1].Milestones);
    }

    [Fact]
    public void A_bank_without_back_pressure_needs_only_a_momentary_nose_drop()
    {
        var spec = TestSyllabus.Part("level-turn", "drop");
        TaskResult Drop(List<TelemetrySample> flown) => ExerciseGrader.Grade(flown, spec, Strictness.Standard).Tasks.Single(t => t.TaskId == "drop");

        // Level, then 35° right: the nose dips for half a second and comes back up as the airspeed builds.
        List<TelemetrySample> samples =
        [
            .. Level(100, 16), .. Fly(116, 1, _ => 2, _ => 105, _ => 0, bank: 35),
            .. Fly(117, 0.5, _ => -0.5, _ => 105, _ => -300, bank: 35), .. Fly(117.5, 5, _ => 2, _ => 110, _ => 0, bank: 35),
        ];
        var early = Drop(samples);
        Assert.Contains("dip", early.Milestones);
        Assert.Equal("watch", early.Current!.StepId);

        // The ten seconds of watching pass by themselves, whatever the nose does.
        samples.AddRange(Fly(122.5, 6, _ => 2, _ => 110, _ => 0, bank: 35));
        Assert.Contains("watch", Drop(samples).Milestones);
    }

    [Fact]
    public void A_bank_to_the_left_does_not_count_as_the_bank_to_the_right()
    {
        List<TelemetrySample> samples = [.. Level(100, 16), .. Fly(116, 5, _ => -1, _ => 105, _ => -300, bank: -30)];
        var drop = ExerciseGrader.Grade(samples, TestSyllabus.Part("level-turn", "drop"), Strictness.Standard).Tasks.Single(t => t.TaskId == "drop");
        Assert.DoesNotContain("dip", drop.Milestones);
    }

    [Fact]
    public void A_level_turn_is_flown_step_by_step_and_graded_on_bank_altitude_and_ball()
    {
        List<TelemetrySample> Turn(double from, double altitude, double slip) =>
            Fly(from, 33, _ => 3, _ => 100, _ => 0, bank: -30).Select(s => s with { AltitudeFtMsl = altitude, SlipDeg = slip }).ToList();
        TaskResult Left(List<TelemetrySample> flown) => ExerciseGrader.Grade(flown, TestSyllabus.Part("level-turn", "left"), Strictness.Standard).Tasks.Single(t => t.TaskId == "left");

        var clean = Left([.. Level(100, 16), .. Turn(116, 3000, 0), .. Level(149, 5)]);
        Assert.True(clean.Passed);
        Assert.Equal(["in", "turn", "out"], clean.Milestones);

        // The ball out by 2° through the turn fails coordination alone.
        var sloppy = Left([.. Level(100, 16), .. Fly(116, 2, _ => 3, _ => 100, _ => 0, bank: -30), .. Turn(118, 3000, 2), .. Level(151, 5)]);
        Assert.Equal(CheckStatus.Pass, sloppy.Checks.Single(c => c.Id == "bank").Status);
        Assert.Equal(CheckStatus.Fail, sloppy.Checks.Single(c => c.Id == "ball").Status);
    }

    [Fact]
    public void A_standard_rate_turn_forgives_a_short_lapse_but_not_a_long_or_a_wide_one()
    {
        var at = 126.0;
        List<TelemetrySample> Rate(double seconds, double rate)
        {
            var part = Fly(at, seconds, _ => 3, _ => 100, _ => 0, bank: 17).Select(s => s with { YawRateDegS = rate }).ToList();
            at += seconds;
            return part;
        }

        var strictness = Strictness.Standard;
        bool Held(params (double Seconds, double Rate)[] parts)
        {
            at = 126.0;
            // Level, then the ten seconds of clearing the area, then the turn.
            List<TelemetrySample> samples = [.. Level(100, 26), .. parts.SelectMany(p => Rate(p.Seconds, p.Rate))];
            return ExerciseGrader.Grade(samples, Load("adv-standard-rate"), strictness).Tasks[^1].Milestones.Contains("rate");
        }

        Assert.True(Held((31, 3)));
        // Four seconds at 4°/s in the middle count toward the thirty.
        Assert.True(Held((12, 3), (4, 4), (15, 3)));
        // Seven seconds is no longer a moment, and 5°/s is outside even the wider limits: the thirty seconds start again.
        Assert.False(Held((12, 3), (7, 4), (15, 3)));
        Assert.False(Held((12, 3), (4, 5), (15, 3)));
        // Up to three seconds outside every limit is a slip, which any step forgives.
        Assert.True(Held((12, 3), (2, 5), (17, 3)));
        Assert.True(Held((12, 3), (0.8, 5), (18.5, 3)));

        // Hardcore: no slips, and the exercise's own allowance is off too.
        strictness = new Strictness("Hardcore", new Dictionary<string, double>(), Slips: false);
        Assert.True(Held((31, 3)));
        Assert.False(Held((12, 3), (0.8, 5), (18.5, 3)));
        Assert.False(Held((12, 3), (4, 4), (15, 3)));
    }

    [Fact]
    public void Limits_graded_over_the_whole_task_are_shown_with_the_step_and_never_hold_it_up()
    {
        // Twelve seconds into the turn, 250 ft above where the task began: outside the 100 ft that is graded.
        var turn = Fly(126, 12, _ => 3, _ => 100, _ => 0, bank: 17).Select(s => s with { YawRateDegS = 3, AltitudeFtMsl = s.AltitudeFtMsl + 250 }).ToList();
        var now = ExerciseGrader.Grade([.. Level(100, 26), .. turn], Load("adv-standard-rate"), Strictness.Standard).Tasks[^1].Current!;

        var altitude = now.Goals.Single(g => g.Field == "altitudeFtMsl");
        Assert.True(altitude is { Aim: true, Throughout: true, Met: false });
        Assert.True(now.HeldS > 10);
    }

    [Fact]
    public void Straight_and_level_is_judged_from_where_the_student_was_established()
    {
        // Settles 300 ft higher than the recording began, then holds perfectly.
        var climb = Fly(100, 20, _ => 5, _ => 105, _ => 900).Select((s, i) => s with { AltitudeFtMsl = 3000 + i * 1.5 }).ToList();
        var level = Level(120, 45).Select(s => s with { AltitudeFtMsl = 3300 }).ToList();

        var task = ExerciseGrader.Grade([.. climb, .. level], Load("straight-level"), Strictness.Standard).Tasks[^1];

        Assert.Equal(CheckStatus.Pass, task.Checks.Single(c => c.Id == "altitude").Status);
    }
}

/// <summary>The ailerons exercise counts the roll-ins where the nose swung away from the roll.</summary>
public class AdverseYawTests
{
    private static ExerciseSpec Load() => TestSyllabus.Part("controls", "ailerons");

    /// <summary>Level, slow, then six reversals between 20° right and left. Sideslip swings against each roll when adverse is set.</summary>
    private static List<TelemetrySample> Flight(bool adverse)
    {
        var samples = new List<TelemetrySample>();
        var t = 100.0;
        void Add(int n, Func<int, (double bank, double roll, double beta, double speed)> at)
        {
            for (var i = 0; i < n; i++, t += 0.1)
            {
                var (bank, roll, beta, speed) = at(i);
                samples.Add(new TelemetrySample
                {
                    SimTimeS = t, PitchDeg = 2, BankDeg = bank, RollRateDegS = roll, BetaDeg = beta, AirspeedKt = speed, VerticalSpeedFpm = 0,
                    AltitudeFtMsl = 3000, HeadingDegTrue = 90, RudderPedalRatio = 0, SlipDeg = 0, OnGround = false, Paused = false, SimRate = 1,
                });
            }
        }

        Add(120, _ => (0, 0, 0, 105));
        Add(40, i => (0, 0, 0, 105 - i));
        Add(40, _ => (0, 0, 0, 75));
        var bank = 0.0;
        for (var r = 0; r < 6; r++)
        {
            var dir = r % 2 == 0 ? 1 : -1;
            // Roll at 8°/s to 20° the other way, then hold for the rest of the prompt.
            var target = 20.0 * dir;
            var steps = (int)(Math.Abs(target - bank) / 0.8);
            var from = bank;
            Add(steps, i => (from + (target - from) * (i + 1) / steps, 8 * dir, adverse ? -2.0 * dir : 0, 75));
            bank = target;
            Add(90, _ => (target, 0, 0, 75));
        }
        Add(120, i => (bank * Math.Max(0, 1 - i / 25.0), 0, 0, 75));
        return samples;
    }

    [Fact]
    public void Every_roll_in_with_the_nose_swinging_away_counts()
    {
        var task = ExerciseGrader.Grade(Flight(adverse: true), Load(), Strictness.Standard).Tasks[^1];
        var check = task.Checks.Single(c => c.Id == "adverse-yaw");

        Assert.Equal(TaskProgress.Complete, task.Status);
        Assert.Equal(CheckStatus.Pass, check.Status);
        Assert.Equal("Seen in 6 of 6", check.Actual);
    }

    [Fact]
    public void Rolling_without_the_nose_swinging_away_is_not_counted()
    {
        var check = ExerciseGrader.Grade(Flight(adverse: false), Load(), Strictness.Standard).Tasks[^1].Checks.Single(c => c.Id == "adverse-yaw");

        Assert.Equal(CheckStatus.Fail, check.Status);
        Assert.Equal("Seen in 0 of 6", check.Actual);
    }
}

/// <summary>The hands-off stability exercise: cruise feet off, climb power feet off, climb power with the ball centered.</summary>
public class LeftTurningTests
{
    private static ExerciseSpec Load() => TestSyllabus.Specs["adv-left-turning"];

    private static IEnumerable<TelemetrySample> Fly(double from, double seconds, Func<double, double> bank, double speed, double throttle, double slip = 1) =>
        Enumerable.Range(0, (int)(seconds * 10)).Select(i => new TelemetrySample
        {
            SimTimeS = from + i * 0.1, PitchDeg = 2, BankDeg = bank(i * 0.1), AirspeedKt = speed, VerticalSpeedFpm = 0, ThrottleRatio = throttle,
            AltitudeFtMsl = 4000, HeadingDegTrue = 90, SlipDeg = slip, OnGround = false, Paused = false, SimRate = 1,
        });

    [Fact]
    public void Each_part_is_measured_on_its_own_and_recorded_not_graded()
    {
        List<TelemetrySample> samples =
        [
            .. Fly(100, 12, _ => 0, 105, 0.7), .. Fly(112, 11, _ => 0, 105, 0.7),
            .. Fly(123, 31, t => -0.1 * t, 105, 0.7),                 // Part one drifts 0.1°/s; its step starts a little before this.
            .. Fly(154, 10, _ => 0, 75, 1),                           // Climb power.
        ];

        // Released, it stays level for 15 s before the left wing drops: the step waits.
        samples.AddRange(Fly(164, 15, _ => 0, 75, 1));
        var waiting = ExerciseGrader.Grade(TestSyllabus.HeldThroughPause(samples, 112), Load(), Strictness.Standard).Tasks[^1];
        Assert.Equal("release", waiting.Current!.StepId);

        samples.AddRange(Fly(179, 6, t => -2.5 * t, 75, 1));
        samples.AddRange(Fly(185, 26, t => -15 - 0.1 * t, 75, 1));  // Part two: settles near 15-18° left.
        samples.AddRange(Fly(211, 5, _ => 0, 75, 1));
        samples.AddRange(Fly(216, 6, _ => 0, 75, 1, slip: 0));      // Ball centered with right rudder.
        samples.AddRange(Fly(222, 31, _ => 0, 75, 1, slip: 0));     // Part three: stays level.
        samples.AddRange(Fly(253, 7, _ => 0, 100, 0.7));

        var task = ExerciseGrader.Grade(TestSyllabus.HeldThroughPause(samples, 112), Load(), Strictness.Standard).Tasks[^1];
        Assert.Equal(["clear", "hands1", "climb", "release", "settle", "recover", "ball", "hands3", "cruise"], task.Milestones);

        var p1 = task.Checks.Single(c => c.Id == "p1");
        var p3 = task.Checks.Single(c => c.Id == "p3");
        Assert.Equal(CheckStatus.NotChecked, p1.Status);
        Assert.Equal("Recorded", p1.Expected);
        Assert.Equal("Moved 2.7°", p1.Actual);
        Assert.Equal("Moved 0.0°", p3.Actual);
        Assert.True(task.Passed, JsonSerializer.Serialize(task));
    }
}

/// <summary>Turns measured across north, and changes measured between steps.</summary>
public class CheckrideTaskTests
{
    private static ExerciseSpec Load(string name) => TestSyllabus.Specs[name];

    private static IEnumerable<TelemetrySample> Fly(double from, double seconds, Func<double, TelemetrySample, TelemetrySample> at) =>
        Enumerable.Range(0, (int)(seconds * 10)).Select(i => at(i * 0.1, new TelemetrySample
        {
            SimTimeS = from + i * 0.1, PitchDeg = 2, BankDeg = 0, AirspeedKt = 105, VerticalSpeedFpm = 0, ThrottleRatio = 0.7,
            AltitudeFtMsl = 5000, HeadingDegTrue = 30, YawRateDegS = 0, SlipDeg = 0, OnGround = false, Paused = false, SimRate = 1,
        }));

    [Fact]
    public void A_half_circle_to_the_left_through_north_counts()
    {
        // Heading 30°, a left turn at 3° per second to 210°, crossing north.
        List<TelemetrySample> s =
        [
            .. Fly(100, 17, (_, x) => x with { AirspeedKt = 100 }), .. Fly(117, 4, (_, x) => x with { AirspeedKt = 100 }),
            .. Fly(121, 58.5, (t, x) => x with { AirspeedKt = 100, BankDeg = -15, YawRateDegS = -3, HeadingDegTrue = (30 - 3 * t + 360) % 360 }),
            .. Fly(179.5, 5, (_, x) => x with { AirspeedKt = 100, HeadingDegTrue = 214.5 }),
        ];

        var task = ExerciseGrader.Grade(s, TestSyllabus.Instrument.Specs["instrument-turns"].ForPart("left"), Strictness.Standard).Tasks[^1];

        Assert.Contains("rollout", task.Milestones);
    }

    [Fact]
    public void A_ninety_degree_left_turn_through_north_counts()
    {
        // Heading 30°, standard-rate left turn to 300°, crossing north.
        List<TelemetrySample> s =
        [
            .. Fly(100, 12, (_, x) => x), .. Fly(112, 11, (_, x) => x), .. Fly(123, 62, (_, x) => x),
            .. Fly(185, 60, (t, x) => x with { ThrottleRatio = 1, AirspeedKt = 74, VerticalSpeedFpm = 600, AltitudeFtMsl = 5000 + t * 10 }),
            .. Fly(245, 12, (_, x) => x with { AltitudeFtMsl = 5600 }),
            .. Fly(257, 30, (t, x) => x with { AltitudeFtMsl = 5600, BankDeg = -15, YawRateDegS = -3, HeadingDegTrue = (30 - 3 * t + 360) % 360 }),
            .. Fly(287, 5, (_, x) => x with { AltitudeFtMsl = 5600, HeadingDegTrue = 300 }),
        ];

        var task = ExerciseGrader.Grade(TestSyllabus.HeldThroughPause(s, 112), TestSyllabus.Advanced.Specs["adv-instrument-basics"], Strictness.Standard).Tasks[^1];

        Assert.Contains("rollout", task.Milestones);
    }

    [Fact]
    public void The_level_off_is_measured_from_the_entry_altitude()
    {
        List<TelemetrySample> s =
        [
            .. Fly(100, 12, (_, x) => x), .. Fly(112, 11, (_, x) => x),
            .. Fly(123, 3, (_, x) => x with { ThrottleRatio = 0.1, BankDeg = 38 }),
            .. Fly(126, 30, (t, x) => x with { ThrottleRatio = 0.1, BankDeg = 38, AirspeedKt = 115, VerticalSpeedFpm = -2000, AltitudeFtMsl = 5000 - t * 33 }),
            .. Fly(156, 8, (_, x) => x with { AltitudeFtMsl = 4010 }),
            .. Fly(164, 12, (_, x) => x with { AltitudeFtMsl = 4010 }),
        ];

        var task = ExerciseGrader.Grade(s, TestSyllabus.Advanced.Specs["adv-emergency-descent"], Strictness.Standard).Tasks[^1];
        var level = task.Checks.Single(c => c.Id == "level-check");

        Assert.True(level.Status == CheckStatus.Pass, JsonSerializer.Serialize(task));
        Assert.Equal("-990 ft", level.Actual);
    }
}

public class SpecShapeTests
{
    [Fact]
    public void Check_ids_never_reuse_a_step_id()
    {
        // Steps and checks are reported in one list, so a shared id makes one of them unreachable.
        foreach (var spec in TestSyllabus.AllSpecs)
        {
            foreach (var task in spec.Tasks)
            {
                var steps = task.Steps.Select(s => s.Id).ToHashSet();
                Assert.All(task.Checks, c => Assert.False(steps.Contains(c.Id), $"{spec.ExerciseId}: check {c.Id} reuses a step id"));
            }
        }
    }
}
