namespace PositiveRate.Authoring;

/// <summary>
/// Where the courses being worked on live: the first of the two things that differ between hosts.
/// In a school on the author's computer it is a folder in the school's data; on a public site it would be storage per account.
/// </summary>
public interface IDraftPlace
{
    /// <summary>Holds one folder per course being worked on, named by the course's id. It need not exist yet.</summary>
    string Folder { get; }
}

/// <summary>What a host can do for an author beyond keeping files. The constructor shows only what its host can do.</summary>
/// <param name="TryInSchool">A course being worked on can be put into a school and flown there.</param>
/// <param name="CaptureFromSim">Values can be taken from a sim as targets.</param>
/// <param name="RegradeRecordings">The author's recordings can be graded again against the course being worked on.</param>
public sealed record HostAbilities(bool TryInSchool, bool CaptureFromSim, bool RegradeRecordings);

/// <param name="Folder">Its folder, named by its id. Only ever read.</param>
/// <param name="Trial">The host has it from a trial of a course being worked on, not as a published version.</param>
public sealed record HostCourse(string Id, string Title, int Version, string Folder, bool Trial = false);

/// <summary>A finished recording of an exercise that the host has of the author's own flying.</summary>
/// <param name="CourseId">The course it was flown in: the one being worked on, or the one that was copied from.</param>
public sealed record HostRecording(string Id, string CourseId, DateTimeOffset At, double Score, bool Passed);

/// <param name="Stored">The grade the host has stored. Null when it has none.</param>
/// <param name="Now">The same flight as the exercise given grades it.</param>
public sealed record RecordingGrades(PositiveRate.Grader.GradeResult? Stored, PositiveRate.Grader.GradeResult Now);

/// <summary>
/// What the host has and can do: the second of the two things that differ between hosts. The constructor knows nothing of a sim,
/// of students, or of accounts: it asks here.
/// </summary>
public interface IAuthoringHost
{
    HostAbilities Abilities { get; }

    IReadOnlyList<HostCourse> Courses();

    /// <summary>
    /// Puts a course being worked on into the host's school, replacing the course of the same id when there is one, so it can be flown.
    /// Asked again after every change. Only called when <see cref="HostAbilities.TryInSchool"/> says so. What the host refuses it says in its own way.
    /// </summary>
    /// <param name="folder">The folder of the course being worked on. Only read.</param>
    Task TryAsync(string folder, CancellationToken ct);

    /// <summary>
    /// Puts a finished version of a course into the host's school, replacing the course of the same id when there is one:
    /// the version others get when the course is exported from there. Only called when <see cref="HostAbilities.TryInSchool"/> says so.
    /// </summary>
    /// <param name="folder">The folder of the course being worked on, its manifest already carrying the version published. Only read.</param>
    Task PublishAsync(string folder, CancellationToken ct);

    /// <summary>
    /// The author's finished recordings of an exercise in the courses named, the latest first.
    /// Only called when <see cref="HostAbilities.RegradeRecordings"/> says so.
    /// </summary>
    IReadOnlyList<HostRecording> Recordings(IReadOnlyCollection<string> courseIds, string exerciseId);

    /// <summary>
    /// Grades one of the author's recordings with the exercise given. Nothing is stored: the recording keeps the grade it has.
    /// Null when the author has no such recording.
    /// </summary>
    RecordingGrades? Grade(string recordingId, PositiveRate.Grader.ExerciseSpec exercise);

    /// <summary>
    /// By telemetry field, for a value to be taken as a target. Null when no sim is connected.
    /// Only called when <see cref="HostAbilities.CaptureFromSim"/> says so.
    /// </summary>
    IReadOnlyDictionary<string, double>? Readings();
}
