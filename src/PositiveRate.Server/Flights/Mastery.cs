using PositiveRate.Grader;

namespace PositiveRate.Server;

/// <summary>
/// The mastery ladder of a lesson. One pass is enough for the course. Each further step is a pass at tighter limits
/// (<see cref="Strictness.LevelFactor"/>), flown when the student comes back to get better: three is confident, five is mastery.
/// </summary>
public static class Mastery
{
    /// <summary>The highest level any of these recordings passed at, with the student's marks counted. Zero when none passed.</summary>
    public static int Level(IEnumerable<RecordingChain> recordings) =>
        recordings.Where(r => r.Grade is { } grade && Marks.Summarize(grade, r.Marks).Passed).Select(r => r.Grade!.Level).DefaultIfEmpty(0).Max();

    /// <summary>
    /// Captain: mastery flown flawlessly. A pass at the top level with a score of 100, nothing accepted by hand, nothing passed with a note
    /// (all green), and not one moment outside the targets of a hold once it had begun.
    /// </summary>
    public static bool Captain(GradeResult grade, MarkSummary summary) =>
        grade.Level >= Strictness.TopLevel && grade.Passed && summary.WaivedCount == 0 && grade.Score >= 100 && grade.Tasks.Sum(t => t.Lapses) == 0
        && !GradeNotes.Any(grade);
}

public sealed record MasteryStanding(int Level, bool Captain);

/// <summary>The mastery of every lesson passed by a recording, for pages that list many lessons.</summary>
public sealed class MasteryService(IAttemptStore store, CourseLibrary library)
{
    /// <summary>By exercise id. A lesson never passed by a recording is left out.</summary>
    public IReadOnlyDictionary<string, MasteryStanding> Of(string userId, string courseId) =>
        store.ListFinishedAttempts(userId, library.Require(courseId).Id).GroupBy(a => a.ExerciseId)
            .Select(g => (Id: g.Key, Recordings: RecordingChain.Of(g, library.SpecOf)))
            .Select(e => (e.Id, Level: Mastery.Level(e.Recordings), Captain: e.Recordings.Any(r => r.Grade is { } grade && Mastery.Captain(grade, Marks.Summarize(grade, r.Marks)))))
            .Where(e => e.Level > 0)
            .ToDictionary(e => e.Id, e => new MasteryStanding(e.Level, e.Captain));
}
