using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

public class LiveGradingTests
{
    private static TelemetrySample At(double t) => new()
    {
        SimTimeS = t, PitchDeg = 2, BankDeg = 0, VerticalSpeedFpm = 0, AirspeedKt = 105, AltitudeFtMsl = 3000, HeadingDegTrue = 90,
        ThrottleRatio = 0.7, SlipDeg = 0, OnGround = false, Paused = false, SimRate = 1,
    };

    private static List<TelemetrySample> Level(double seconds, Func<TelemetrySample, TelemetrySample>? change = null) =>
        Enumerable.Range(0, (int)(seconds * 10)).Select(i => At(100 + i * 0.1)).Select(s => change?.Invoke(s) ?? s).ToList();

    [Fact]
    public void Checks_are_not_judged_before_the_first_step_is_done()
    {
        var grade = ExerciseGrader.Grade(Level(6), TestSyllabus.Specs["straight-level"], Strictness.Standard);

        Assert.Equal(0, grade.Score);
        Assert.All(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Actual != "Not reached"), c => Assert.Equal(CheckStatus.NotChecked, c.Status));
    }

    [Fact]
    public void A_step_on_a_field_the_aircraft_does_not_report_is_done_but_not_checked()
    {
        var spec = TestSyllabus.Advanced.Specs["adv-carb-heat"];
        var grade = ExerciseGrader.Grade(Level(30, s => s with { AirspeedKt = 100 }), spec, Strictness.Standard);

        var heat = grade.Tasks[^1].Checks.Single(c => c.Id == "heat");
        Assert.Equal(CheckStatus.NotChecked, heat.Status);
        Assert.Equal("Not reported by this aircraft", heat.Actual);
    }

    [Fact]
    public void A_crash_voids_the_recording()
    {
        var samples = Level(20);
        samples[^1] = samples[^1] with { Crashed = true };

        var grade = ExerciseGrader.Grade(samples, TestSyllabus.Specs["straight-level"], Strictness.Standard);

        Assert.False(grade.Integrity.Valid);
        Assert.Contains("The aircraft crashed during this recording.", grade.Integrity.Issues);
    }

    /// <summary>Live grading sees the recording grow one sample at a time, so it must cope with a step that completes on the newest sample.</summary>
    [Fact]
    public void Every_exercise_grades_at_every_length_of_a_growing_recording()
    {
        var samples = Enumerable.Range(0, 220).Select(i => At(100 + i * 0.1)).ToList();
        foreach (var spec in TestSyllabus.Units)
        {
            for (var count = 1; count <= samples.Count; count++)
            {
                var soFar = samples.GetRange(0, count);
                var problem = Record.Exception(() => ExerciseGrader.Grade(soFar, spec, Strictness.Standard));
                Assert.True(problem is null, $"{spec.ExerciseId} failed at {count} samples: {problem?.Message}");
            }
        }
    }
}
