using System.Text.Json.Serialization;

namespace PositiveRate.Grader;

[JsonConverter(typeof(KebabEnumConverter<MarkKind>))]
public enum MarkKind
{
    /// <summary>A failed check the student counts as passed.</summary>
    Waiver,
    /// <summary>The student's yes or no to a check that can't be measured.</summary>
    Manual,
    /// <summary>Whether the student noticed something the exercise asks them to watch for.</summary>
    Observation,
}

/// <summary>ItemId is a check id, or for an observation its own id.</summary>
public sealed record Mark(MarkKind Kind, int Try, string TaskId, string ItemId, bool Value);

public sealed record MarkSummary(bool Passed, int WaivedCount, IReadOnlyDictionary<string, bool> TaskPassed, IReadOnlyList<MarkSummary>? Tries = null, IReadOnlyList<string>? PartsPassed = null);

/// <summary>
/// Student marks sit on top of the grade and never change it.
/// Integrity problems (acceleration, repositioning) and tasks that weren't flown can't be marked away,
/// and a hand-marked check answered "no" keeps its task from passing.
/// </summary>
public static class Marks
{
    public static GradeResult GradeOfTry(GradeResult grade, int tryNumber) =>
        grade.Tries?.FirstOrDefault(t => t.Number == tryNumber)?.Grade ?? grade;

    /// <summary>Only failed checks can be waived, and only hand-marked checks answered.</summary>
    public static bool Allows(GradeResult grade, ExerciseSpec spec, Mark mark)
    {
        bool HasCheck(CheckStatus status) => GradeOfTry(grade, mark.Try).Tasks
            .Any(t => t.TaskId == mark.TaskId && t.Checks.Any(c => c.Id == mark.ItemId && c.Status == status));

        return mark.Kind switch
        {
            MarkKind.Waiver => HasCheck(CheckStatus.Fail),
            MarkKind.Manual => HasCheck(CheckStatus.Manual),
            MarkKind.Observation => spec.Tasks.Any(t => t.Id == mark.TaskId && t.Notice.Any(n => n.Id == mark.ItemId)),
            _ => false,
        };
    }

    /// <summary>
    /// A part passes when any one of its tries does, counting the marks made on that try, and a recording passes when every part has.
    /// Each task is reported from the try its part is taken from: the first that passed, or else the best.
    /// </summary>
    public static MarkSummary Summarize(GradeResult grade, IReadOnlyCollection<Mark> marks)
    {
        if (grade.Tries is not { Count: > 0 } tries || grade.Parts is not { } parts)
        {
            var only = SummarizeTry(grade, 1, marks);
            return only with { PartsPassed = only.Passed ? [PartSpec.Whole] : [] };
        }

        var each = tries.Select(t => SummarizeTry(t.Grade, t.Number, marks)).ToList();
        var taken = parts.Select(p =>
        {
            var own = tries.Where(t => t.PartId == p.PartId).ToList();
            var from = own.FirstOrDefault(t => each[t.Number - 1].Passed) ?? own.MaxBy(t => t.Grade.Score);
            return (Part: p.PartId, Summary: from is null ? null : each[from.Number - 1]);
        }).ToList();
        var taskPassed = grade.Tasks.ToDictionary(t => t.TaskId, t => taken.Any(p => p.Summary is { } s && s.TaskPassed.GetValueOrDefault(t.TaskId)));
        return new MarkSummary(
            taken.All(p => p.Summary?.Passed == true), taken.Sum(p => p.Summary?.WaivedCount ?? 0), taskPassed,
            tries.Count > 1 ? each : null, taken.Where(p => p.Summary?.Passed == true).Select(p => p.Part).ToList());
    }

    private static MarkSummary SummarizeTry(GradeResult grade, int tryNumber, IReadOnlyCollection<Mark> marks)
    {
        bool Marked(MarkKind kind, string taskId, string itemId, bool value) =>
            marks.Any(m => m.Kind == kind && m.Try == tryNumber && m.TaskId == taskId && m.ItemId == itemId && m.Value == value);

        var waived = 0;
        var taskPassed = new Dictionary<string, bool>();
        foreach (var task in grade.Tasks)
        {
            var failed = task.Checks.Where(c => c.Status == CheckStatus.Fail).ToList();
            var accepted = failed.Count(c => Marked(MarkKind.Waiver, task.TaskId, c.Id, true));
            var denied = task.Checks.Any(c => c.Status == CheckStatus.Manual && Marked(MarkKind.Manual, task.TaskId, c.Id, false));
            waived += accepted;
            taskPassed[task.TaskId] = task.Status != TaskProgress.NotPerformed && accepted == failed.Count && !denied;
        }

        return new MarkSummary(grade.Integrity.Valid && taskPassed.Values.All(p => p), waived, taskPassed);
    }
}
