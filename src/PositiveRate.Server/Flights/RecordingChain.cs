using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>
/// One recording as the student sees it: the sitting it began with and every sitting that continued it, shown and graded as one.
/// Each sitting is stored as its own recording, on whatever flight it was made, so their sim times overlap. Here the later ones are
/// moved along the time axis to follow one another, and their tries are numbered in one row.
/// </summary>
public sealed class RecordingChain
{
    /// <summary>The pause shown between two sittings on the timeline.</summary>
    private const double GapSeconds = 30;

    private readonly List<double> _shifts;

    /// <summary>Which sitting, and which of its tries, each try of the whole stands for. Index 0 is try 1.</summary>
    private readonly List<(Attempt Sitting, int Try)> _tries;

    /// <param name="sittings">The first sitting, then the ones that continued it, in the order they were flown. At least one.</param>
    public RecordingChain(IReadOnlyList<Attempt> sittings, ExerciseSpec? spec)
    {
        Sittings = sittings;
        var shifts = new List<double> { 0 };
        for (var i = 1; i < sittings.Count; i++)
        {
            var before = sittings[i - 1];
            shifts.Add((before.EndSimS ?? before.StartSimS) + shifts[i - 1] + GapSeconds - sittings[i].StartSimS);
        }

        _shifts = shifts;
        var tries = new List<(Attempt Sitting, int Try)>();
        var graded = new List<TryResult>();
        for (var i = 0; i < sittings.Count; i++)
        {
            if (sittings[i].Grade is not { } grade) continue;

            foreach (var t in grade.Tries ?? [new TryResult(1, sittings[i].StartSimS, sittings[i].EndSimS ?? sittings[i].StartSimS, grade, [], spec?.Parts[0].Id ?? PartSpec.Whole)])
            {
                tries.Add((sittings[i], t.Number));
                graded.Add(t.Shifted(shifts[i], tries.Count));
            }
        }

        _tries = tries;
        // One sitting is shown exactly as it was graded. Several are graded together from all their tries.
        Grade = sittings.Count == 1 || spec is null || graded.Count == 0 ? First.Grade : RecordingGrader.Combine(spec, graded);
        Marks = sittings.Count == 1
            ? First.Marks
            : sittings.SelectMany(s => s.Marks.Select(m => (Sitting: s, Mark: m)))
                .Select(x => (x.Mark, Number: tries.FindIndex(t => t.Sitting.Id == x.Sitting.Id && t.Try == x.Mark.Try) + 1))
                .Where(x => x.Number > 0)
                .Select(x => x.Mark with { Try = x.Number })
                .ToList();
    }

    public IReadOnlyList<Attempt> Sittings { get; }

    /// <summary>The sitting the recording began with. Its id is the recording's.</summary>
    public Attempt First => Sittings[0];

    public Attempt Last => Sittings[^1];

    /// <summary>The grade of the whole recording, with every try of every sitting. Null when nothing was graded.</summary>
    public GradeResult? Grade { get; }

    /// <summary>The student's marks, on the tries as the whole numbers them.</summary>
    public IReadOnlyList<Mark> Marks { get; }

    public bool Finished => Sittings.All(s => s.Status == AttemptStatus.Finished);

    /// <summary>A mark made on a try of the whole, as the sitting that holds that try stores it.</summary>
    /// <exception cref="InvalidRequestException">The recording has no such try.</exception>
    public (Attempt Sitting, Mark Mark) Stored(Mark mark)
    {
        if (Sittings.Count == 1) return (First, mark);
        if (mark.Try < 1 || mark.Try > _tries.Count) throw new InvalidRequestException("This recording has no such try.");

        var (sitting, number) = _tries[mark.Try - 1];
        return (sitting, mark with { Try = number });
    }

    /// <summary>Every sample of the recording on its one timeline.</summary>
    public IReadOnlyList<TelemetrySample> Samples(Func<Attempt, IReadOnlyList<TelemetrySample>> read) =>
        Sittings.Count == 1
            ? read(First)
            : Sittings.SelectMany((s, i) => read(s).Select(sample => sample with { SimTimeS = sample.SimTimeS + _shifts[i] })).ToList();

    /// <summary>
    /// The recordings given, grouped into the ones the student sees: each with the sittings that continued it, newest recording first.
    /// A sitting whose earlier one is gone stands alone as a recording.
    /// </summary>
    public static IReadOnlyList<RecordingChain> Of(IEnumerable<Attempt> attempts, Func<Attempt, ExerciseSpec?> specOf)
    {
        var all = attempts.OrderBy(a => a.StartedAt).ToList();
        var byId = all.ToDictionary(a => a.Id);
        string Root(Attempt a)
        {
            var seen = new HashSet<string>();
            while (a.ContinuesId is { } earlier && byId.TryGetValue(earlier, out var before) && seen.Add(a.Id)) a = before;
            return a.Id;
        }

        return all.GroupBy(Root)
            .Select(g => new RecordingChain(g.ToList(), specOf(g.First())))
            .OrderByDescending(c => c.Last.StartedAt)
            .ToList();
    }
}

/// <summary>Groups stored recordings into the ones a student sees: each with every sitting that continued it.</summary>
public sealed class RecordingChains(IAttemptStore store, CourseLibrary library)
{
    /// <summary>Finished recordings only, newest first.</summary>
    public IReadOnlyList<RecordingChain> Of(string userId, string courseId, string exerciseId) =>
        RecordingChain.Of(store.ListFinishedAttempts(userId, courseId, exerciseId), library.SpecOf);

    /// <summary>The recording a stored one belongs to. One that never finished stands alone.</summary>
    /// <exception cref="NotFoundException">There is no such recording, or it is another student's.</exception>
    public RecordingChain Containing(string userId, string attemptId)
    {
        var attempt = Access.Owned(store.GetAttempt(attemptId), userId);
        return Of(userId, attempt.CourseId, attempt.ExerciseId).FirstOrDefault(c => c.Sittings.Any(s => s.Id == attempt.Id))
            ?? new RecordingChain([attempt], library.SpecOf(attempt));
    }
}
