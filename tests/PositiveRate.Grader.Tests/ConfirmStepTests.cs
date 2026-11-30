using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>Steps that can't be measured and wait for the student to say they are done, as the view calls of the first lesson do.</summary>
public class ConfirmStepTests
{
    private static readonly ExerciseSpec Views = TestSyllabus.Part("familiarization", "views");

    private static List<TelemetrySample> Parked(double seconds) => Enumerable.Range(0, (int)(seconds * 10))
        .Select(i => new TelemetrySample { SimTimeS = 100 + i * 0.1, PitchDeg = 0, BankDeg = 0, OnGround = true, Paused = false, SimRate = 1 })
        .ToList();

    [Fact]
    public void A_step_that_waits_for_the_student_never_moves_on_by_itself()
    {
        var task = ExerciseGrader.Grade(Parked(300), Views, Strictness.Standard).Tasks[0];

        Assert.Empty(task.Milestones);
        Assert.Equal("forward", task.Current!.StepId);
    }

    [Fact]
    public void The_students_word_ends_it_as_done_not_as_skipped_and_the_next_one_waits_in_turn()
    {
        var task = ExerciseGrader.Grade(Parked(300), Views, Strictness.Standard, [new StepSkip("views", "forward", 140)]).Tasks[0];

        Assert.Equal(["forward"], task.Milestones);
        var step = task.Checks.Single(c => c.Id == "forward");
        Assert.Equal(CheckStatus.Manual, step.Status);
        Assert.Equal("Done by you at 40 s", step.Actual);
        Assert.Equal("high", task.Current!.StepId);
    }

    [Fact]
    public void A_part_with_nothing_measured_scores_full_once_every_step_is_done_and_nothing_before()
    {
        var steps = Views.Tasks[0].Steps.Select((s, i) => new StepSkip("views", s.Id, 110 + i * 5)).ToList();

        Assert.Equal(100, ExerciseGrader.Grade(Parked(60), Views, Strictness.Standard, steps).Score);
        Assert.Equal(0, ExerciseGrader.Grade(Parked(60), Views, Strictness.Standard, steps.Take(3).ToList()).Score);
    }

    [Fact]
    public void Only_a_manual_step_can_wait_for_the_students_word()
    {
        var steps = Views.Tasks[0].Steps.Select((s, i) => i == 0 ? s with { Manual = false } : s).ToList();
        var spec = Views with { Tasks = [Views.Tasks[0] with { Pattern = new SequencePattern { Steps = steps } }] };

        Assert.Contains(SpecValidator.Problems(spec), p => p.Contains("must be a manual step", StringComparison.Ordinal));
    }
}
