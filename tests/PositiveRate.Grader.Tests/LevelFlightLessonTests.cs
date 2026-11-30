using System.Text.Json;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>The lessons that teach trimmed level flight, and the shared opening task every later exercise starts from.</summary>
public class LevelFlightLessonTests
{
    private static ExerciseSpec Load(string name) => TestSyllabus.Specs[name];

    private static TelemetrySample At(double t) => new()
    {
        SimTimeS = t, PitchDeg = 2, BankDeg = 0, VerticalSpeedFpm = 0, AirspeedKt = 100, AltitudeFtMsl = 4000, HeadingDegTrue = 90,
        EngineRpm = 2300, ThrottleRatio = 0.7, SlipDeg = 0, RudderPedalRatio = 0, OnGround = false, Paused = false, SimRate = 1,
    };

    /// <summary>Level cruise from one time to another, with each sample changed by what the test needs. The change gets the seconds since 'from'.</summary>
    private static IEnumerable<TelemetrySample> Fly(double from, double to, Func<double, TelemetrySample, TelemetrySample>? change = null) =>
        Enumerable.Range(0, (int)Math.Round((to - from) * 10)).Select(i => change is null ? At(from + i * 0.1) : change(i * 0.1, At(from + i * 0.1)));

    /// <summary>One try at a part of an exercise, named "exercise/part".</summary>
    private static GradeResult Grade(string part, IEnumerable<TelemetrySample> flight) =>
        ExerciseGrader.Grade(flight.ToList(), TestSyllabus.Part(part.Split('/')[0], part.Split('/')[1]), Strictness.Standard);

    [Fact]
    public void Every_exercise_that_starts_from_level_flight_opens_with_the_same_task()
    {
        var counted = 0;
        foreach (var course in TestSyllabus.OurCourses)
        {
            var opening = course.Entries["level"] with { Opening = true };
            var starting = course.Specs.Values.Where(s => s.Entry == "level").ToList();
            counted += starting.Count;

            Assert.All(starting, s => Assert.Equal(opening, s.Tasks[0]));
            Assert.All(starting, s => Assert.True(s.Tasks.Count > 1));
        }

        Assert.True(counted > 30);
    }

    [Fact]
    public void An_exercise_that_names_an_unknown_opening_is_refused()
    {
        var json = JsonSerializer.Serialize(Load("straight-level") with { Entry = "inverted", Parts = [], Tasks = Load("straight-level").Tasks.Where(t => !t.Opening).ToList() }, SyllabusJson.Options);

        Assert.Contains("no shared opening task named 'inverted'", Assert.Throws<InvalidDataException>(() => SyllabusJson.Read(json, "test", TestSyllabus.Entries)).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_elevator_part_is_flown_step_by_step_nose_down_then_nose_up_and_waits_for_the_airspeed_to_return()
    {
        // Level 12 s, then each way: the nose moved 4° over two seconds, the airspeed following at 1 kt a second for 16 s, level again, and the airspeed coming back.
        IEnumerable<TelemetrySample> Way(double from, int sign) =>
        [
            .. Fly(from, from + 18, (t, s) => s with { PitchDeg = 2 - sign * Math.Min(4, t * 2), VerticalSpeedFpm = -sign * 900, AirspeedKt = 100 + sign * Math.Min(16, t) }),
            .. Fly(from + 18, from + 40, (t, s) => s with { PitchDeg = 2 - sign * Math.Max(0, 4 - t * 2), AirspeedKt = 100 + sign * Math.Max(0, 16 - t) }),
        ];
        var grade = Grade("controls/elevator", TestSyllabus.HeldThroughPause([.. Fly(100, 112), .. Way(112, 1), .. Way(152, -1)], 112));

        Assert.True(grade.Passed, JsonSerializer.Serialize(grade));
        Assert.Equal(["nose", "speed", "level", "back"], grade.Tasks.Single(t => t.TaskId == "push").Milestones);
        Assert.Equal(["nose", "speed", "level", "back"], grade.Tasks.Single(t => t.TaskId == "pull").Milestones);
    }

    [Fact]
    public void A_nose_held_down_without_the_airspeed_changing_stays_on_that_step()
    {
        var grade = Grade("controls/elevator", TestSyllabus.HeldThroughPause([.. Fly(100, 112), .. Fly(112, 160, (_, s) => s with { PitchDeg = -2, VerticalSpeedFpm = -900 })], 112));

        Assert.Equal("speed", grade.Tasks.Single(t => t.TaskId == "push").Current!.StepId);
        Assert.Equal(TaskProgress.NotPerformed, grade.Tasks.Single(t => t.TaskId == "pull").Status);
    }

    [Fact]
    public void Power_for_level_cruise_follows_the_airspeed_up_and_down()
    {
        var grade = Grade("level-flight/power",
        [
            .. Fly(100, 115),
            .. Fly(115, 130, (t, s) => s with { EngineRpm = 2500, AirspeedKt = 100 + Math.Min(8, t * 0.8) }),
            .. Fly(130, 145, (t, s) => s with { EngineRpm = 2100, AirspeedKt = 108 - Math.Min(12, t * 1.2) }),
            .. Fly(145, 160),
        ]);

        Assert.True(grade.Passed, JsonSerializer.Serialize(grade));
        Assert.Equal(["cruise", "settled", "more", "faster", "less", "slower", "back"], grade.Tasks[0].Milestones);
    }

    [Fact]
    public void Cruise_power_outside_its_margin_does_not_begin_the_power_lesson()
    {
        var grade = Grade("level-flight/power", Fly(100, 130, (_, s) => s with { EngineRpm = 2600, AirspeedKt = 112 }));

        Assert.Empty(grade.Tasks[0].Milestones);
    }

    [Fact]
    public void Trimming_passes_when_the_aircraft_holds_its_altitude_hands_off()
    {
        var grade = Grade("level-flight/trim", Fly(100, 185));

        Assert.True(grade.Passed, JsonSerializer.Serialize(grade));
    }

    [Fact]
    public void Trimming_fails_when_the_aircraft_sinks_once_released_the_second_time()
    {
        // Held level for the first 53 s (hold, trim, first release), retrimmed, then let go 63 s in and sinking at 600 ft/min.
        var grade = Grade("level-flight/trim", [.. Fly(100, 163), .. Fly(163, 185, (t, s) => s with { VerticalSpeedFpm = -600, AltitudeFtMsl = 4000 - t * 10 })]);
        var task = grade.Tasks[0];

        Assert.Equal(CheckStatus.Fail, task.Checks.Single(c => c.Id == "second").Status);
        Assert.False(grade.Passed);
    }

    [Fact]
    public void Straight_and_level_hands_off_passes_from_power_to_letting_go()
    {
        // Starts slow at low power, as Set up leaves it, then the routine: power, attitude, trim, ball, hands off.
        var grade = Grade("level-flight/routine",
        [
            .. Fly(100, 110, (t, s) => s with { EngineRpm = 1900, AirspeedKt = 90 }),
            .. Fly(110, 125, (t, s) => s with { AirspeedKt = 90 + Math.Min(10, t) }),
            .. Fly(125, 175),
        ]);

        Assert.True(grade.Passed, JsonSerializer.Serialize(grade));
        Assert.Equal(["power", "level", "trim", "ball", "release"], grade.Tasks[0].Milestones);
    }

    [Fact]
    public void The_level_attitude_is_found_again_from_nose_high_and_from_nose_low()
    {
        // Level 12 s, nose 5° up for 6 s, level 10 s, nose 5° down for 6 s, level 10 s.
        var grade = Grade("level-flight/picture",
        [
            .. Fly(100, 112),
            .. Fly(112, 118, (_, s) => s with { PitchDeg = 7, VerticalSpeedFpm = 800 }),
            .. Fly(118, 128),
            .. Fly(128, 134, (_, s) => s with { PitchDeg = -3, VerticalSpeedFpm = -800 }),
            .. Fly(134, 144),
        ]);

        Assert.True(grade.Passed, JsonSerializer.Serialize(grade));
        Assert.Equal(["level", "up", "from-up", "down", "from-down"], grade.Tasks[0].Milestones);
    }

    [Fact]
    public void A_nose_left_high_never_counts_as_back_at_the_level_attitude()
    {
        var grade = Grade("level-flight/picture", [.. Fly(100, 112), .. Fly(112, 160, (_, s) => s with { PitchDeg = 7, VerticalSpeedFpm = 800 })]);

        Assert.Equal("from-up", grade.Tasks[0].Current!.StepId);
        Assert.False(grade.Passed);
    }

    [Fact]
    public void A_wing_that_drops_past_ten_degrees_hands_off_fails_that_check_only()
    {
        // Power 3 s, level 10 s, trim 10 s, ball 5 s: the yoke is released 28 s in, and the wing starts down 2 s later.
        var grade = Grade("level-flight/routine", [.. Fly(100, 130), .. Fly(130, 140, (t, s) => s with { BankDeg = -1.5 * t }), .. Fly(140, 215)]);
        var task = grade.Tasks[0];

        Assert.Equal(CheckStatus.Fail, task.Checks.Single(c => c.Id == "off-bank").Status);
        Assert.Equal(CheckStatus.Pass, task.Checks.Single(c => c.Id == "off-altitude").Status);
    }
}
