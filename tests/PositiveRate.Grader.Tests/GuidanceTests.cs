using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>The instructor's prompts are decided from the grade alone, so every client hears the same thing.</summary>
public class GuidanceTests
{
    private static readonly ExerciseSpec StraightLevel = TestSyllabus.Specs["straight-level"];

    private static TelemetrySample At(double t, string? aircraft = "C172") => new()
    {
        SimTimeS = t, PitchDeg = 2, BankDeg = 0, VerticalSpeedFpm = 0, AirspeedKt = 105, AltitudeFtMsl = 3000, HeadingDegTrue = 90,
        ThrottleRatio = 0.7, SlipDeg = 0, OnGround = false, Paused = false, SimRate = 1, AircraftIcao = aircraft,
    };

    private static List<TelemetrySample> Level(double seconds, string? aircraft = "C172") =>
        Enumerable.Range(0, (int)(seconds * 10)).Select(i => At(100 + i * 0.1, aircraft)).ToList();

    [Fact]
    public void Each_prompt_is_given_once_as_its_step_is_reached()
    {
        var guidance = new Guidance(StraightLevel);
        var run = new GradingRun(StraightLevel, Strictness.Standard);
        var said = new List<string>();
        foreach (var sample in Level(50))
        {
            run.Add(sample);
            said.AddRange(guidance.NewPrompts(run.Result()));
        }

        Assert.Equal(StraightLevel.Tasks.SelectMany(t => t.Guide).Select(g => g.Say), said);
    }

    [Fact]
    public void Progress_names_the_prompt_in_force()
    {
        IReadOnlyList<TaskGuide> After(double seconds) => Guidance.Progress(StraightLevel, ExerciseGrader.Grade(Level(seconds), StraightLevel, Strictness.Standard));

        // The task after the shared opening has no prompt in force until the opening is done.
        Assert.Equal([new TaskGuide("establish", 0, false), new TaskGuide("main", -1, false)], After(2));
        // Then it waits through the pause in which the student holds what the opening established, and only then is its first prompt in force.
        Assert.Equal([new TaskGuide("establish", 1, true), new TaskGuide("main", -1, false)], After(13));
        Assert.Equal([new TaskGuide("establish", 1, true), new TaskGuide("main", 0, false)], After(18));
        Assert.All(After(50), g => Assert.True(g.Complete));
    }

    [Fact]
    public void Another_aircraft_than_the_exercise_is_written_for_is_noted_without_voiding_the_recording()
    {
        var grade = ExerciseGrader.Grade(Level(50, "B738"), StraightLevel, Strictness.Standard);

        Assert.True(grade.Passed);
        Assert.Contains(grade.Integrity.Notes!, n => n.Contains("written for the C172", StringComparison.Ordinal) && n.Contains("B738", StringComparison.Ordinal));
        Assert.Empty(ExerciseGrader.Grade(Level(45), StraightLevel, Strictness.Standard).Integrity.Notes!);
        Assert.Empty(ExerciseGrader.Grade(Level(45, null), StraightLevel, Strictness.Standard).Integrity.Notes!);
    }
}
