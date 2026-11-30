namespace PositiveRate.Grader;

/// <summary>
/// The tries of a recording a debrief lists. A try left before its part was finished says nothing about how the part was flown,
/// and a row of them buries the ones that do. So each part shows its finished tries or, when it has none, only its last one,
/// so a part that was begun is never missing. The grade still holds every try.
/// </summary>
public static class TriesToRead
{
    public static IReadOnlyList<int> Of(GradeResult grade)
    {
        var tries = grade.Tries ?? [];
        return tries
            .Where(t => Finished(t) || (t.Number == tries.Last(o => o.PartId == t.PartId).Number && !tries.Any(o => o.PartId == t.PartId && Finished(o))))
            .Select(t => t.Number)
            .ToList();
    }

    private static bool Finished(TryResult t) => t.Grade.Tasks.Count > 0 && t.Grade.Tasks.All(r => r.Status == TaskProgress.Complete);
}
