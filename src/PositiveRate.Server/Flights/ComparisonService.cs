using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>A student's recordings of one exercise side by side: the list of them, and the best, median, and worst to overlay on one chart.</summary>
public sealed class ComparisonService(AttemptSamples samples, CourseLibrary library, RecordingChains chains)
{
    /// <summary>Each compared task is charted from this long before it began.</summary>
    private const double LeadInSeconds = 3;

    /// <summary>Comparison charts keep one sample in five: two a second is plenty for an overlay.</summary>
    private const int KeepEvery = 5;

    /// <summary>The graded recordings of an exercise, newest first. A recording that was continued is one entry, under the id of its first sitting.</summary>
    public IReadOnlyList<AttemptSummary> Summaries(string userId, string courseId, string exerciseId) =>
        chains.Of(userId, courseId, exerciseId).Where(c => c.Grade is not null).Select(Summarize).ToList();

    public Comparison Compare(string userId, string courseId, string exerciseId)
    {
        var spec = library.Require(courseId).Find(exerciseId) ?? throw new NotFoundException();
        var ranked = chains.Of(userId, courseId, exerciseId).Where(c => c.Grade is not null).OrderByDescending(c => c.Grade!.Score).ToList();
        if (ranked.Count == 0) return new Comparison(0, null, null, null, []);

        var (best, median, worst) = (ranked[0], ranked[ranked.Count / 2], ranked[^1]);
        var picks = new[] { (Label: "Best", Attempt: best), (Label: "Median", Attempt: median), (Label: "Worst", Attempt: worst) }.DistinctBy(p => p.Attempt.First.Id);
        return new Comparison(
            ranked.Count, best.Grade!.Score, median.Grade!.Score, worst.Grade!.Score,
            picks.Select(p => new CompareEntry(p.Label, p.Attempt.First.Id, p.Attempt.Grade!.Score, TaskSeries(p.Attempt, spec))).ToList());
    }

    private static AttemptSummary Summarize(RecordingChain recording)
    {
        var grade = recording.Grade!;
        var summary = Marks.Summarize(grade, recording.Marks);
        var passed = summary.PartsPassed ?? [];
        var parts = grade.Parts ?? [];
        return new AttemptSummary(
            recording.First.Id, recording.First.StartedAt, grade.Score, Math.Max(1, TriesToRead.Of(grade).Count), grade.Passed, summary.Passed, summary.WaivedCount, grade.SyllabusVersion, grade.GraderVersion,
            passed, parts.Where(p => passed.Contains(p.PartId)).ToDictionary(p => p.PartId, p => p.Score), parts.Where(p => p.Tries > 0).Select(p => p.PartId).ToList(), recording.Last.FlightId,
            grade.Level, Mastery.Captain(grade, summary), GradeNotes.Any(grade));
    }

    /// <summary>Each flown task's charted fields, by task and then by field, with time counted from the task's start.</summary>
    private Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> TaskSeries(RecordingChain recording, ExerciseSpec spec)
    {
        var all = new FlightReplay(recording.Samples(samples.For));
        return recording.Grade!.Tasks.Where(t => t.StartS is not null).ToDictionary(t => t.TaskId, t =>
        {
            var start = t.StartS!.Value;
            var flown = all.Between(start - LeadInSeconds, t.EndS, KeepEvery);
            return (IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>)spec.Focus.ToDictionary(f => f.Field.Name, f => flown.Series(f.Field, start));
        });
    }
}
