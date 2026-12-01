using System.Reflection;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// The rule: wherever a check grades a quantity the instructor has a cue for, the miss and the way to correct are said
/// while the check can still be saved, a margin inside the graded limit, at every strictness and at every level that is coached.
/// It holds by construction: the cue is worked out from the check itself (<see cref="CheckSpec.Watched"/>), not from the band a step waits for.
/// These tests hold it for every check of every exercise of our courses, so a new exercise, a new kind of check, or a new graded quantity
/// can't bring back a cue that comes after the grade is lost.
/// </summary>
public class CueBeforeTheLimitTests
{
    /// <summary>The same as the school's: a step held at least this long is a hold, a shorter one is an event.</summary>
    private const double HeldSeconds = 5;

    /// <summary>The kinds of check that state no band to cue from, each with why. A new kind is added here with its reason, or it states its band.</summary>
    private static readonly Dictionary<string, string> NoBand = new()
    {
        ["spread"] = "Limits how much a reading moves between its lowest and highest, not where it is: there is no side to name.",
        ["maxRate"] = "Limits how fast a reading changes: once it is measured it has happened, and the correction is to be smoother next time.",
        ["maxDiff"] = "Compares two controls with each other: the drill's own row shows it, and no reading drifts toward a limit.",
        ["maxDuration"] = "Times a stretch: nothing is read that could be corrected.",
        ["duration"] = "Times a stretch: nothing is read that could be corrected.",
        ["strayed"] = "A distance over the ground from a line the student sees outside: the drill is to judge it by eye.",
        ["closed"] = "Judged once, where a figure on the ground ends.",
        ["returned"] = "Judged once, at the end of the task.",
        ["change"] = "Asks for a change to be made at all: the prompt says so, and nothing is held.",
        ["leads"] = "Compares the timing of two readings after the fact.",
        ["opposes"] = "Compares the direction of two readings after the fact.",
        ["manual"] = "Confirmed by the student, never measured.",
        ["sinkLoad"] = "Shown, never graded: an estimate of what the sink rate at touchdown meant in G.",
    };

    /// <summary>
    /// Quantities that are graded over a stretch and have no cue, each with why: none of them drifts toward a limit.
    /// A new graded quantity gets a cue (<see cref="Cues.Margin"/> and a line), or is added here with its reason.
    /// </summary>
    private static readonly Dictionary<string, string> NoCue = new()
    {
        ["onGround"] = "A wheel is on the ground or not: by the time it reads, it has happened.",
        ["downwindGearOnGround"] = "A wheel is on the ground or not: by the time it reads, it has happened.",
        ["stallWarning"] = "The horn sounds or not, and the student hears it before the instructor could say so.",
        ["leftBrakeRatio"] = "A control the prompt says to leave alone or to use: its position is the student's own doing, not a drift.",
        ["rightBrakeRatio"] = "A control the prompt says to leave alone or to use: its position is the student's own doing, not a drift.",
        ["rudderPedalRatio"] = "A control the prompt says to leave alone or to use: its position is the student's own doing, not a drift.",
        ["rollIntoWindRatio"] = "A control the prompt says to hold into the wind: its position is the student's own doing, not a drift.",
        ["runwayAlongM"] = "A place along the runway is reached, not held.",
        ["avionicsOn"] = "A switch is on or off, and remembering it is the lesson: its position is the student's own doing, not a drift.",
        ["strobesOn"] = "A switch is on or off, and remembering it is the lesson: its position is the student's own doing, not a drift.",
        ["taxiLightOn"] = "A switch is on or off, and remembering it is the lesson: its position is the student's own doing, not a drift.",
        ["landingLightOn"] = "A switch is on or off, and remembering it is the lesson: its position is the student's own doing, not a drift.",
        ["mixtureRatio"] = "A control the prompt says to set: its position is the student's own doing, not a drift.",
        ["autopilotServosOn"] = "The autopilot is engaged or not: engaging it is the student's own doing, not a drift.",
        ["gpsCdiDots"] = "Graded only with the autopilot in NAV, which holds the course itself: a deviation is a wrong mode or needle source, shown on the annunciator, not a drift for a cue to correct.",
    };

    /// <summary>The school's three profiles, and the grader's own standard.</summary>
    private static readonly IReadOnlyList<Strictness> Profiles =
    [
        Strictness.Standard,
        Profile("Relaxed", 1.5),
        Profile("Realistic PPL", 1),
        Profile("Strict", 0.7),
    ];

    private static Strictness Profile(string name, double by) =>
        new(name, new[] { "altitude", "speed", "attitude", "heading", "smoothness", "duration" }.ToDictionary(c => c, _ => by));

    private sealed record Graded(string Where, TaskSpec Task, CheckSpec Check)
    {
        public TelemetryField? Field => Check switch { FieldCheck f => f.Field, AtStepCheck a => a.Field, _ => null };

        public string Kind => SpecTypes.NameOf(Check.GetType());

        public bool StatesBand => Check.GetType().GetMethod(nameof(CheckSpec.Watched))!.DeclaringType != typeof(CheckSpec);

        /// <summary>Read at one moment the student is flying toward (a lift-off, a touchdown, the end of a short step), or as a change between two moments.</summary>
        // A check read at one moment, a step's end or the first moment its conditions let through (the sink rate as the wheels touch), can't be saved by a word before it.
        public bool Event => Check is AtStepCheck a && (a.FromStep is not null || Task.Steps.First(s => s.Id == a.Step).HoldSeconds < HeldSeconds)
            || Check is ScopedCheck { First: true };
    }

    /// <summary>Every check that passes or fails, of every task flown step by step, of every exercise of our courses.</summary>
    private static List<Graded> Everything() => TestSyllabus.OurCourses
        .SelectMany(course => course.Specs.Values.SelectMany(spec => spec.Tasks
            .Where(task => task.Pattern is SequencePattern && !task.Opening)
            .SelectMany(task => task.Checks.Where(c => !c.Info).Select(c => new Graded($"{course.Id}/{spec.ExerciseId}/{task.Id}/{c.Id}", task, c)))))
        .ToList();

    [Fact]
    public void Every_kind_of_check_states_its_band_or_says_why_it_has_none()
    {
        var silent = SpecTypes.Checks.Where(k => k.Type.GetMethod(nameof(CheckSpec.Watched))!.DeclaringType == typeof(CheckSpec)).Select(k => k.Name).ToList();

        Assert.Equal(NoBand.Keys.Order(), silent.Order());
    }

    [Fact]
    public void Every_quantity_graded_over_a_stretch_has_a_cue_or_says_why_it_has_none()
    {
        var graded = Everything().Where(g => g.StatesBand && !g.Event && g.Field is not null).ToList();
        var without = graded.Where(g => Cues.Margin(g.Field!.Name) is null && !NoCue.ContainsKey(g.Field.Name)).Select(g => $"{g.Where} ({g.Field})").ToList();

        Assert.Empty(without);
        // A reason kept for a quantity that got a cue since, or that nothing grades any more, would hide the next gap.
        Assert.DoesNotContain(NoCue.Keys, f => Cues.Margin(f) is not null || graded.All(g => g.Field!.Name != f));
    }

    /// <summary>
    /// Each check is put in the middle of what it allows, where nothing may be said, and then just past each edge of what the instructor watches:
    /// there the miss must have a line, and the check itself must still pass. So the word always comes before the limit.
    /// </summary>
    [Fact]
    public void A_miss_is_named_while_the_check_can_still_be_saved_at_every_level_and_strictness()
    {
        var graded = Everything().Where(g => g.StatesBand && !g.Event && g.Field is not null && Cues.Margin(g.Field.Name) is not null).ToList();
        var faults = new List<string>();
        foreach (var g in graded)
        {
            // Level five is flown unseen, with nothing judged in sight and so no cues: the levels the instructor speaks at are the four below.
            foreach (var strictness in Profiles.SelectMany(p => Enumerable.Range(1, Strictness.TopLevel - 1).Select(level => p with { Level = level })))
            {
                if (Fault(g, strictness) is { } fault) faults.Add($"{g.Where} at {strictness.Name} level {strictness.Level}: {fault}");
            }
        }

        Assert.True(faults.Count == 0, $"{faults.Count} of {graded.Count} checks:\n{string.Join("\n", faults.Take(40))}");
        // The rule is about most of what is graded, not a corner of it.
        Assert.True(graded.Count > 300, $"Only {graded.Count} checks were tried.");
    }

    private static string? Fault(Graded g, Strictness strictness)
    {
        var field = g.Field!;
        var home = 0.0;
        if (Watch(g, strictness, home, home) is not { } first) return "the check is being read and watches nothing";

        // Where the check's band doesn't hold zero, its middle is found from what it watches.
        if (!first.Met) home = first.Op switch { "near" or "absnear" => first.Value, "<=" => first.Value - Cues.Margin(field.Name)!.Value, ">=" => first.Value + Cues.Margin(field.Name)!.Value, _ => 0 };
        var middle = Watch(g, strictness, home, home)!;
        if (!middle.Met) return $"a miss in the middle of the band ({middle.Op} {middle.Value})";

        var step = 1e-6 * Math.Max(1, Math.Abs(middle.Value));
        double[] past = middle.Op switch
        {
            "near" => [middle.Value - middle.Tol!.Value - step, middle.Value + middle.Tol.Value + step],
            "absnear" => [middle.Value + middle.Tol!.Value + step, .. middle.Value - middle.Tol.Value - step > 0 ? new[] { middle.Value - middle.Tol.Value - step } : []],
            "abs<=" => [-middle.Value - step, middle.Value + step],
            "<=" => [middle.Value + step],
            ">=" => [middle.Value - step],
            _ => [],
        };
        if (past.Length == 0) return $"nothing to try for {middle.Op}";

        foreach (var reading in past)
        {
            var watched = Watch(g, strictness, home, reading)!;
            if (watched.Met) return $"no miss just past the watched edge, at {reading}";
            if (Cues.Line(watched) is null) return $"no line for a miss at {reading} ({watched.Op} {watched.Value})";
            if (g.Check.Evaluate(Context(g, strictness, home, reading, done: true)) is { Status: not CheckStatus.Pass } lost)
                return $"the check is already lost where the cue begins, at {reading}: {lost.Actual}, expected {lost.Expected}";
        }

        return null;
    }

    private static GoalStatus? Watch(Graded g, Strictness strictness, double home, double reading) =>
        g.Check.Watched(Context(g, strictness, home, reading, done: false));

    /// <summary>
    /// The check in the middle of being read: the steps it measures from are done, the one it reads is being held, and its stretch so far is
    /// one reading at home and the one of this moment. With done, the same stretch as the grade sees it once the step it is read at has ended.
    /// </summary>
    private static CheckContext Context(Graded g, Strictness strictness, double home, double reading, bool done)
    {
        var before = Sample(g.Field!, 0, -1);
        var stretch = new List<TelemetrySample> { Sample(g.Field!, home, 0), Sample(g.Field!, reading, 1) };
        var (step, from, relativeTo) = g.Check switch
        {
            ScopedCheck s => (s.Step, s.FromStep, (s as BandCheck)?.RelativeTo ?? (s as OvershootCheck)?.RelativeTo),
            AtStepCheck a => (a.Step, null, null),
            _ => (null, null, null),
        };
        var ends = new[] { from, relativeTo }.OfType<string>().Distinct().ToDictionary(id => id, _ => before);
        // A check read at the end of a step only has its reading once the step has ended.
        if (done && g.Check is AtStepCheck) ends[step!] = stretch[^1];
        return new CheckContext
        {
            Whole = stretch,
            WithLeadIn = stretch,
            Established = stretch,
            Reference = new Reference([stretch[0]], TelemetryField.Get("pitchDeg"), g.Field!.Name == "pitchDeg" ? home : 0),
            Strictness = strictness,
            Began = stretch[0],
            Finished = done,
            StepEnds = ends,
            StepSamples = step is null ? [] : new Dictionary<string, List<TelemetrySample>> { [step] = stretch },
            Latest = done ? null : stretch[^1],
            HeldStep = done ? null : step,
        };
    }

    private static TelemetrySample Sample(TelemetryField field, double value, double t)
    {
        var sample = new TelemetrySample { SimTimeS = t };
        var name = char.ToUpperInvariant(field.Name[0]) + field.Name[1..];
        typeof(TelemetrySample).GetProperty(name, BindingFlags.Public | BindingFlags.Instance)!.SetValue(sample, value);
        return sample;
    }

    [Fact]
    public void A_fast_short_field_final_is_cued_while_the_airspeed_checks_still_pass()
    {
        // The flight that showed the gap: the step waits for 63.5 ±11 kts, the checks pass 56 to 71, and at 70 nothing was said.
        var spec = TestSyllabus.Extreme.Specs["short-field"].ForPart("landing");
        var run = new GradingRun(spec, Strictness.Standard);
        var cues = new Cues();
        var said = new List<(double T, double Along, string Line)>();
        var now = new TelemetrySample
        {
            SimTimeS = 0, AirspeedKt = 70, GroundSpeedKt = 70, VerticalSpeedFpm = -450, PitchDeg = -1, BankDeg = 0, SlipDeg = 0, HeightFtAgl = 400, HeightAboveRunwayFt = 400,
            AltitudeFtMsl = 1400, RunwayAlongM = -2000, CenterlineOffsetM = 0, FlapRatio = 1, ThrottleRatio = 0.3, OnGround = false, NoseGearOnGround = false, Paused = false, SimRate = 1,
        };
        while (now.RunwayAlongM < -20)
        {
            now = now with { SimTimeS = now.SimTimeS + 0.1, RunwayAlongM = now.RunwayAlongM + 3.6 };
            run.Add(now);
            var grade = run.Result();
            if (cues.Next(run.Watched(HeldSeconds), now.SimTimeS) is { } line) said.Add((now.SimTimeS, now.RunwayAlongM!.Value, line));

            // Never lost: 70 kts is inside 56 to 71.
            Assert.DoesNotContain(grade.Tasks.SelectMany(t => t.Checks), c => c.Id is "approach-speed" or "approach-held" && c.Status == CheckStatus.Fail);
        }

        Assert.All(said, s => Assert.Equal("Airspeed. You are fast.", s.Line));
        // Said first within seconds of the hold beginning, and again past the end of the final step, where no step is in hand until the threshold is called.
        Assert.True(said[0].T < 10, $"First said at {said[0].T} s.");
        Assert.Contains(said, s => s.Along is > -600 and < -200);
    }

    [Fact]
    public void Nothing_is_said_on_a_final_flown_at_the_book_airspeed()
    {
        var spec = TestSyllabus.Extreme.Specs["short-field"].ForPart("landing");
        var run = new GradingRun(spec, Strictness.Standard);
        var cues = new Cues();
        var now = new TelemetrySample
        {
            SimTimeS = 0, AirspeedKt = 61, GroundSpeedKt = 61, VerticalSpeedFpm = -450, PitchDeg = -1, BankDeg = 0, SlipDeg = 0, HeightFtAgl = 400, HeightAboveRunwayFt = 400,
            AltitudeFtMsl = 1400, RunwayAlongM = -2000, CenterlineOffsetM = 0, FlapRatio = 1, ThrottleRatio = 0.3, OnGround = false, NoseGearOnGround = false, Paused = false, SimRate = 1,
        };
        while (now.RunwayAlongM < -20)
        {
            now = now with { SimTimeS = now.SimTimeS + 0.1, RunwayAlongM = now.RunwayAlongM + 3.1 };
            run.Add(now);
            run.Result();
            Assert.Null(cues.Next(run.Watched(HeldSeconds), now.SimTimeS));
        }
    }

    [Theory]
    [InlineData(1, 68.5, true)]
    [InlineData(1, 67.5, false)]
    public void The_watched_edge_is_a_margin_inside_the_limit(int level, double airspeed, bool missed)
    {
        // 56 to 71 kts: a third of the room is 2.5 kts, so the edge is at 68.5 and at 58.5.
        var check = new RangeCheck { Id = "speed", Label = "Speed", Field = TelemetryField.Get("airspeedKt"), Min = 56, Max = 71 };
        var g = new Graded("made up", null!, check);

        var watched = Watch(g, Strictness.Standard with { Level = level }, 63.5, airspeed + (missed ? 0.01 : 0))!;

        Assert.Equal(!missed, watched.Met);
    }

    [Fact]
    public void A_level_and_a_strict_profile_move_the_watched_edge_in_with_the_limit()
    {
        var check = new DeviationCheck { Id = "alt", Label = "Altitude", Field = TelemetryField.Get("altitudeFtMsl"), Limit = 100, Category = "altitude" };
        var g = new Graded("made up", null!, check);

        // ±100 ft is watched from 70 ft (the margin is 30 ft at most); at level four of the strict profile ±49 ft is watched from 32.7.
        Assert.True(Watch(g, Strictness.Standard, 5000, 5069)!.Met);
        Assert.False(Watch(g, Strictness.Standard, 5000, 5071)!.Met);
        Assert.True(Watch(g, Profile("Strict", 0.7) with { Level = 4 }, 5000, 5032)!.Met);
        Assert.False(Watch(g, Profile("Strict", 0.7) with { Level = 4 }, 5000, 5033)!.Met);
        Assert.Equal("Altitude. You are high.", Cues.Line(Watch(g, Strictness.Standard, 5000, 5071)!));
    }
}
