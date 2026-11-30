namespace PositiveRate.Grader;

/// <summary>
/// How exactly one part was flown in one try, from 0 to 100: the average of its measured checks alone.
/// A try's score also counts every step that was done, which lifts it toward 100 however the flying went.
/// </summary>
public static class Precision
{
    /// <param name="part">The exercise as the grader saw it for the try: only that part's tasks.</param>
    /// <returns>Null when the try doesn't count: the part wasn't flown to its end, a step was skipped, or the recording is void.</returns>
    public static double? Of(ExerciseSpec part, GradeResult grade)
    {
        if (!grade.Integrity.Valid || grade.Tasks.Count == 0 || grade.Tasks.Any(t => t.Status != TaskProgress.Complete)) return null;

        var scores = new List<double>();
        foreach (var result in grade.Tasks)
        {
            if (part.Tasks.FirstOrDefault(t => t.Id == result.TaskId) is not { } task) return null;

            var steps = task.Steps.Select(s => s.Id).ToHashSet();
            if (result.Checks.Any(c => steps.Contains(c.Id) && c.Status == CheckStatus.NotChecked)) return null;

            scores.AddRange(result.Checks.Where(c => !steps.Contains(c.Id) && c.Score is not null).Select(c => c.Score!.Value));
        }

        return scores.Count == 0 ? null : Rounding.ToTenth(scores.Average());
    }
}
