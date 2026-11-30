using System.Text.Json;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// What holds of every grade whatever is flown: how it is scored, what voids it, and what the student's own marks can change.
/// Flown on the trim part of level flight, which has one measured check (the altitude over the second hands-off stretch) and one answered by hand.
/// </summary>
public class IntegrityAndScoreTests
{
    private const string Measured = "second";
    private const string ByHand = "hands-off";

    private static readonly ExerciseSpec Spec = TestSyllabus.Part("level-flight", "trim");

    private static TelemetrySample At(double t) => new()
    {
        SimTimeS = t, PitchDeg = 2, BankDeg = 0, VerticalSpeedFpm = 0, AirspeedKt = 100, AltitudeFtMsl = 4000, HeadingDegTrue = 90,
        EngineRpm = 2300, ThrottleRatio = 0.7, SlipDeg = 0, RudderPedalRatio = 0, OnGround = false, Paused = false, SimRate = 1,
        LatitudeDeg = 40, LongitudeDeg = -100,
    };

    /// <summary>The whole part flown level, with the altitude drifting this far over the second hands-off stretch.</summary>
    private static List<TelemetrySample> Flown(double driftFt = 0, double seconds = 85) =>
        Enumerable.Range(0, (int)(seconds * 10)).Select(i => At(100 + i * 0.1))
            .Select(s => s.SimTimeS < 163 ? s : s with { AltitudeFtMsl = 4000 - driftFt * Math.Min(1, (s.SimTimeS - 163) / 15) })
            .ToList();

    private static GradeResult Grade(List<TelemetrySample> samples, Strictness? strictness = null) => ExerciseGrader.Grade(samples, Spec, strictness ?? Strictness.Standard);

    private static CheckResult Check(GradeResult grade, string id) => grade.Tasks[0].Checks.Single(c => c.Id == id);

    private static List<TelemetrySample> With(List<TelemetrySample> samples, double from, double to, Func<TelemetrySample, TelemetrySample> change) =>
        samples.Select(s => s.SimTimeS >= from && s.SimTimeS < to ? change(s) : s).ToList();

    private static List<Mark> EveryFailedCheckWaived(GradeResult grade) =>
        grade.Tasks.SelectMany(t => t.Checks.Where(c => c.Status == CheckStatus.Fail).Select(c => new Mark(MarkKind.Waiver, 1, t.TaskId, c.Id, true))).ToList();

    [Fact]
    public void A_clean_flight_passes_and_leaves_the_hand_marked_check_to_the_student()
    {
        var grade = Grade(Flown());

        Assert.True(grade.Passed, JsonSerializer.Serialize(grade));
        Assert.Equal(CheckStatus.Manual, Check(grade, ByHand).Status);
    }

    [Fact]
    public void A_forgiving_profile_passes_what_the_default_fails()
    {
        var flight = Flown(driftFt: 150);
        var relaxed = new Strictness("Relaxed", new Dictionary<string, double> { ["altitude"] = 2 });

        Assert.Equal(CheckStatus.Fail, Check(Grade(flight), Measured).Status);
        Assert.Equal(CheckStatus.Pass, Check(Grade(flight, relaxed), Measured).Status);
    }

    [Fact]
    public void The_grade_records_the_strictness_used()
    {
        var grade = Grade(Flown(), new Strictness("Relaxed", new Dictionary<string, double> { ["altitude"] = 2 }));

        Assert.Equal("Relaxed", grade.Strictness);
        Assert.Equal(2, grade.Multipliers["altitude"]);
    }

    [Fact]
    public void Better_flying_scores_higher()
    {
        var clean = Grade(Flown()).Score;
        var sloppy = Grade(Flown(driftFt: 80)).Score;

        Assert.True(clean > sloppy, $"{clean} vs {sloppy}");
    }

    [Fact]
    public void Answering_no_to_a_hand_marked_check_keeps_the_task_from_passing()
    {
        var grade = Grade(Flown());

        Assert.False(Marks.Summarize(grade, [new Mark(MarkKind.Manual, 1, grade.Tasks[0].TaskId, ByHand, false)]).Passed);
        Assert.True(Marks.Summarize(grade, []).Passed);
    }

    [Fact]
    public void A_field_the_aircraft_cannot_report_is_not_checked_rather_than_failed()
    {
        var grade = Grade(With(Flown(), 150, 200, s => s with { AltitudeFtMsl = null }));

        Assert.Equal(CheckStatus.NotChecked, Check(grade, Measured).Status);
        Assert.True(grade.Passed);
    }

    [Fact]
    public void A_pause_is_noted_but_does_not_void_the_recording()
    {
        var grade = Grade(With(Flown(), 120, 123, s => s with { Paused = true }));

        Assert.True(grade.Integrity.Valid);
        Assert.True(grade.Passed);
        Assert.Contains(grade.Integrity.Notes!, n => n.StartsWith("The sim was paused", StringComparison.Ordinal));
    }

    [Fact]
    public void A_pause_is_not_also_reported_as_time_acceleration()
    {
        var samples = Flown();
        samples[50] = samples[50] with { Paused = true, SimRate = 0 };

        Assert.Empty(Grade(samples).Integrity.Issues);
    }

    [Fact]
    public void Time_acceleration_voids_the_recording()
    {
        var grade = Grade(With(Flown(), 120, 150, s => s with { SimRate = 4 }));

        Assert.False(grade.Integrity.Valid);
        Assert.False(grade.Passed);
    }

    [Fact]
    public void Repositioning_voids_the_recording()
    {
        var grade = Grade(With(Flown(), 130, 200, s => s with { LatitudeDeg = 45 }));

        Assert.False(grade.Integrity.Valid);
    }

    [Fact]
    public void Waiving_every_failed_check_passes_without_changing_the_grade()
    {
        var grade = Grade(Flown(driftFt: 150));
        Assert.False(grade.Passed);

        var summary = Marks.Summarize(grade, EveryFailedCheckWaived(grade));

        Assert.True(summary.Passed);
        Assert.True(summary.WaivedCount > 0);
        Assert.False(grade.Passed);
        Assert.False(Marks.Summarize(grade, []).Passed);
    }

    [Fact]
    public void A_task_that_was_not_flown_to_its_end_does_not_pass_by_itself()
    {
        var grade = Grade(Flown(seconds: 30));

        Assert.Equal(TaskProgress.Unfinished, grade.Tasks[0].Status);
        Assert.False(grade.Passed);
        Assert.False(Marks.Summarize(grade, []).Passed);
    }

    [Fact]
    public void Waivers_cannot_excuse_an_accelerated_recording()
    {
        var grade = Grade(With(Flown(driftFt: 150), 120, 150, s => s with { SimRate = 4 }));

        Assert.False(Marks.Summarize(grade, EveryFailedCheckWaived(grade)).Passed);
    }

    [Fact]
    public void The_same_samples_give_the_same_grade()
    {
        Assert.Equal(JsonSerializer.Serialize(Grade(Flown(driftFt: 40))), JsonSerializer.Serialize(Grade(Flown(driftFt: 40))));
    }
}
