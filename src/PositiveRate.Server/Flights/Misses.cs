using PositiveRate.Grader;

namespace PositiveRate.Server;

/// <summary>What a try failed, for the student to read while the next one is flown: the failed items of the debrief's assessment, in the order flown.</summary>
public static class Misses
{
    public static IReadOnlyList<Missed> Of(ExerciseSpec part, GradeResult grade)
    {
        if (grade.Passed) return [];
        if (!grade.Integrity.Valid) return [.. grade.Integrity.Issues.Select(issue => new Missed("Recording", issue))];

        return [.. grade.Tasks.SelectMany(t => t.Checks
            .Where(c => c.Status == CheckStatus.Fail)
            .Select(c => new Missed(part.Tasks.FirstOrDefault(s => s.Id == t.TaskId)?.Title ?? t.TaskId, c.Label, c.Expected, c.Actual)))];
    }
}
