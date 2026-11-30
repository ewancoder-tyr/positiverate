using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>A recording stays open until the student ends it, and can hold several tries.</summary>
public class RecordingTests
{
    private static readonly ExerciseSpec Spec = SyllabusJson.Read("""
        {
          "exerciseId": "test", "syllabusVersion": 1, "aircraft": "C172", "focus": [],
          "tasks": [{
            "id": "turn", "title": "Turn", "how": [], "notice": [], "checks": [],
            "guide": [{ "after": "start", "say": "Bank." }],
            "pattern": { "kind": "sequence", "steps": [
              { "id": "in", "text": "Bank", "conditions": [{ "field": "bankDeg", "op": ">=", "value": 20 }], "holdSeconds": 3 },
              { "id": "out", "text": "Level", "conditions": [{ "field": "bankDeg", "op": "<=", "value": 5 }], "holdSeconds": 3 }
            ] }
          }]
        }
        """, "test");

    private sealed class Flight
    {
        public readonly List<TelemetrySample> Samples = [];
        private double _t = 1000;

        public double Now => _t;

        public Flight Fly(double seconds, double bank, bool onGround = false)
        {
            for (var i = 0; i < seconds * 10; i++)
            {
                _t += 0.1;
                Samples.Add(new TelemetrySample { SimTimeS = _t, PitchDeg = 2, BankDeg = bank, AltitudeFtMsl = 3000, OnGround = onGround, SimRate = 1 });
            }

            return this;
        }

        public Flight Maneuver() => Fly(6, 30).Fly(6, 0);
    }

    private static GradeResult Grade(Flight f, params double[] tries) => RecordingGrader.Grade(f.Samples, Spec, Strictness.Standard, null, TestSyllabus.Tries(Spec, tries));

    [Fact]
    public void Each_try_is_graded_on_its_own_and_the_recording_takes_the_best()
    {
        var f = new Flight().Fly(5, 0); // Try 1 never banks.
        var second = f.Now;
        f.Maneuver();

        var grade = Grade(f, second);

        Assert.Equal(2, grade.Tries!.Count);
        Assert.False(grade.Tries[0].Grade.Passed);
        Assert.True(grade.Tries[1].Grade.Passed);
        Assert.True(grade.Passed);
    }

    [Fact]
    public void A_skip_only_applies_to_the_try_it_was_pressed_in()
    {
        var f = new Flight().Fly(2, 0);
        var skipAt = f.Now;
        f.Fly(2, 0);
        var second = f.Now;
        f.Fly(5, 0);

        var grade = RecordingGrader.Grade(f.Samples, Spec, Strictness.Standard, [new StepSkip("turn", "in", skipAt)], TestSyllabus.Tries(Spec, [second]));

        Assert.Contains("in", grade.Tries![0].Grade.Tasks[0].Milestones);
        Assert.DoesNotContain("in", grade.Tries[1].Grade.Tasks[0].Milestones);
    }

    [Fact]
    public void Flying_on_after_the_exercise_cannot_void_it()
    {
        var grade = Grade(new Flight().Maneuver().Fly(20, 0, onGround: true));

        Assert.True(grade.Integrity.Valid);
        Assert.True(grade.Passed);
    }

    [Fact]
    public void A_maneuver_flown_again_without_a_press_is_the_students_own_flying()
    {
        var grade = Grade(new Flight().Maneuver().Fly(10, 0).Maneuver().Fly(10, 0).Maneuver());

        var only = Assert.Single(grade.Tries!);
        Assert.Empty(only.PossibleRepeats);
    }

    /// <summary>The search for repeats is switched off in recordings, and kept working for the day it is wanted again.</summary>
    [Fact]
    public void The_search_for_repeats_still_finds_them_when_asked()
    {
        var flight = new Flight().Maneuver().Fly(10, 0).Maneuver().Fly(10, 0).Maneuver();

        var repeats = ExerciseGrader.FindRepeats(flight.Samples, Spec, Strictness.Standard);

        Assert.Equal(2, repeats.Count);
        Assert.Empty(ExerciseGrader.FindRepeats(new Flight().Maneuver().Fly(60, 0).Samples, Spec, Strictness.Standard));
    }

    [Fact]
    public void A_debrief_lists_finished_tries_and_the_last_try_of_a_part_never_finished()
    {
        GradeResult G(TaskProgress status) => new("x", 1, "5", "S", new Dictionary<string, double>(), false, 50, new Integrity(true, []),
            [new TaskResult("t", status, false, 50, 0, 1, [], [], [], [])]);
        TryResult Try(int number, string part, bool finished) => new(number, number, number + 1, G(finished ? TaskProgress.Complete : TaskProgress.Unfinished), [], part);
        var whole = G(TaskProgress.Complete) with
        {
            // Part a: left early, finished, left early, finished. Part b: left early twice, never finished.
            Tries = [Try(1, "a", false), Try(2, "a", true), Try(3, "b", false), Try(4, "a", false), Try(5, "a", true), Try(6, "b", false)],
        };

        Assert.Equal([2, 5, 6], TriesToRead.Of(whole));
        Assert.Empty(TriesToRead.Of(G(TaskProgress.Complete)));
    }

    [Fact]
    public void Marks_stay_with_their_own_try()
    {
        var failing = new CheckResult("c", "C", "", "", CheckStatus.Fail, 0);
        GradeResult G(bool valid) => new("x", 1, "5", "S", new Dictionary<string, double>(), false, 50, new Integrity(valid, []),
            [new TaskResult("t", TaskProgress.Complete, false, 50, 0, 1, [], [], [], [failing])]);
        var whole = G(true) with { Tries = [new TryResult(1, 0, 1, G(true), []), new TryResult(2, 2, 3, G(true), [])], Parts = [new PartResult(PartSpec.Whole, 1, false, 50, 2)] };

        var summary = Marks.Summarize(whole, [new Mark(MarkKind.Waiver, 2, "t", "c", true)]);

        Assert.False(summary.Tries![0].Passed);
        Assert.True(summary.Tries[1].Passed);
        Assert.True(summary.Passed);
    }
}
