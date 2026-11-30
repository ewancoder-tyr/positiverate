using PositiveRate.Grader;

namespace PositiveRate.Authoring;

/// <summary>One check as a recording was graded before and as the course being worked on grades it now. The "before" values are null for a check the stored grade does not have.</summary>
public sealed record RegradedCheck(
    string TaskId, string CheckId, string Label,
    string? ExpectedBefore, string? ActualBefore, CheckStatus? StatusBefore, double? ScoreBefore,
    string ExpectedNow, string ActualNow, CheckStatus StatusNow, double? ScoreNow);

/// <param name="ScoreBefore">The stored grade's score. Null, with <paramref name="PassedBefore"/>, when the recording has no stored grade.</param>
public sealed record Regraded(double? ScoreBefore, bool? PassedBefore, double ScoreNow, bool PassedNow, IReadOnlyList<RegradedCheck> Checks);

/// <summary>
/// Shows what a change of limits does to a flight already flown: one of the author's recordings is graded again with the exercise as
/// the course being worked on has it on disk. The host grades, with the school's own grader; nothing is stored, and the recording
/// keeps its grade. The recordings offered are those flown in the course itself (after a trial) and in the course it was copied from.
/// </summary>
public sealed class DraftRegrade(DraftFolders folders, IAuthoringHost host)
{
    /// <exception cref="AuthoringException">There is no such course being worked on, or the host has no recordings.</exception>
    public IReadOnlyList<HostRecording> Recordings(string id, string exerciseId)
    {
        var folder = folders.Existing(id);
        RequireAbility();
        var from = ManifestFile.In(folder)?.ClonedFrom?.Id;
        return host.Recordings(from is null ? [id] : [id, from], exerciseId);
    }

    /// <exception cref="AuthoringException">There is no such course, exercise, or recording, or a school would refuse the course as it stands.</exception>
    public Regraded Regrade(string id, string exerciseId, string recordingId)
    {
        var folder = folders.Existing(id);
        RequireAbility();
        var read = CourseReader.Read(folder);
        if (read.Course is not { } course) throw AuthoringException.Invalid($"The course can't be graded with yet: {read.Refused!.Problem}");

        var exercise = course.Find(exerciseId) ?? throw new AuthoringException(404, $"The course has no exercise '{exerciseId}'.");
        var grades = host.Grade(recordingId, exercise) ?? throw new AuthoringException(404, "There is no such recording.");
        var before = Lines(grades.Stored).ToDictionary(line => (line.TaskId, line.Check.Id), line => line.Check);
        return new Regraded(grades.Stored?.Score, grades.Stored?.Passed, grades.Now.Score, grades.Now.Passed,
            [.. Lines(grades.Now).Select(line =>
            {
                var was = before.GetValueOrDefault((line.TaskId, line.Check.Id));
                return new RegradedCheck(line.TaskId, line.Check.Id, line.Check.Label, was?.Expected, was?.Actual, was?.Status, was?.Score,
                    line.Check.Expected, line.Check.Actual, line.Check.Status, line.Check.Score);
            })]);
    }

    private void RequireAbility()
    {
        if (!host.Abilities.RegradeRecordings) throw AuthoringException.Conflict("There are no recordings here to grade again.");
    }

    private static IEnumerable<(string TaskId, CheckResult Check)> Lines(GradeResult? grade) =>
        grade?.Tasks.SelectMany(task => task.Checks.Select(check => (task.TaskId, check))) ?? [];
}
