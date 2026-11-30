using Microsoft.Extensions.Configuration;
using PositiveRate.Authoring;
using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>Drafts are kept in the school's data, never among the installed courses.</summary>
public sealed class SchoolDraftPlace(IConfiguration config) : IDraftPlace
{
    public string Folder { get; } = Path.Combine(Path.GetFullPath(config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required.")), "drafts");
}

/// <summary>
/// What this school is to the constructor. This and the lines that mount the constructor are all the school knows of it.
/// </summary>
public sealed class SchoolAuthoringHost(
    CourseLibrary library, CourseInstaller installer, IConfiguration config, TimeProvider time,
    ICurrentUser user, IAttemptStore attempts, AttemptSamples samples, ProfileService profiles, LiveFlights live, CourseTrials trials) : IAuthoringHost
{
    private readonly string _dataDir = Path.GetFullPath(config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required."));

    public HostAbilities Abilities { get; } = new(TryInSchool: true, CaptureFromSim: true, RegradeRecordings: true);

    /// <summary>A course is a trial while the last thing that put it into the school was a trial: publishing forgets that.</summary>
    public IReadOnlyList<HostCourse> Courses() => [.. library.Listed.Select(c => new HostCourse(c.Id, c.Manifest.Title, c.Manifest.Version, c.Folder, trials.IsTrial(c.Id)))];

    public IReadOnlyList<HostRecording> Recordings(IReadOnlyCollection<string> courseIds, string exerciseId) =>
        [.. courseIds.SelectMany(course => attempts.ListFinishedAttempts(user.UserId, course, exerciseId))
            // One whose telemetry a backup left out can't be graded again, so it isn't offered.
            .Where(attempt => attempt.Grade is not null && samples.Kept(attempt))
            .OrderByDescending(attempt => attempt.StartedAt)
            .Select(attempt => new HostRecording(attempt.Id, attempt.CourseId, attempt.StartedAt, attempt.Grade!.Score, attempt.Grade.Passed))];

    /// <summary>
    /// Grades as <see cref="AttemptService.Regrade"/> does (raw telemetry, the student's strictness, the level flown, its tries and skips),
    /// but with the exercise given, and stores nothing. One sitting of a recording is graded, as it was when it was flown.
    /// </summary>
    public RecordingGrades? Grade(string recordingId, ExerciseSpec exercise)
    {
        if (attempts.GetAttempt(recordingId) is not { } attempt || attempt.UserId != user.UserId || attempt.Status != AttemptStatus.Finished) return null;

        var flown = samples.For(attempt);
        if (!AttemptSamples.Cover(attempt, flown)) return null;

        var strictness = profiles.Active(user.UserId) with { Level = attempt.Grade?.Level ?? 1 };
        return new RecordingGrades(attempt.Grade, RecordingGrader.Grade(flown, exercise, strictness, attempt.Skips, attempt.TryStarts));
    }

    /// <summary>The last sample of the connected flight, by field. A field the aircraft does not report is left out.</summary>
    public IReadOnlyDictionary<string, double>? Readings() => live.ForUser(user.UserId)?.Snapshot().Last is { } sample
        ? TelemetryField.All.Select(field => (field.Name, Value: field.Read(sample))).Where(f => f.Value is not null).ToDictionary(f => f.Name, f => f.Value!.Value)
        : null;

    /// <summary>
    /// Puts the course into the school to be flown. What it replaces is kept aside like any replaced course, unless it is this school's
    /// earlier trial of the same course, untouched since: that is a copy of what the author still has, and is let go.
    /// </summary>
    public async Task TryAsync(string folder, CancellationToken ct)
    {
        var id = await InstallAsync(folder, ct);
        Directory.CreateDirectory(Path.GetDirectoryName(Trial(id))!);
        await File.WriteAllTextAsync(Trial(id), CourseFingerprint.Of(library.Require(id).Folder), ct);
    }

    /// <summary>Forgets the trial: from then on the school's copy is kept aside when anything replaces it.</summary>
    public async Task PublishAsync(string folder, CancellationToken ct)
    {
        var trial = Trial(await InstallAsync(folder, ct));
        if (File.Exists(trial)) File.Delete(trial);
    }

    /// <summary>
    /// Installs from an archive like any other course, so the installer checks it again.
    /// </summary>
    private async Task<string> InstallAsync(string folder, CancellationToken ct)
    {
        installer.RequireNoRecording();
        var id = Path.GetFileName(folder);
        Directory.CreateDirectory(_dataDir);
        await using var archive = new FileStream(Path.Combine(_dataDir, $"try-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
        CourseArchiveWriter.Write(folder, archive, time.GetLocalNow());
        archive.Position = 0;
        await installer.InstallAsync(archive, sha256: null, replace: true, ct, expectedId: id, nothingToLose: installed => IsOwnTrial(id, installed));
        return id;
    }

    /// <summary>Whether a course folder in the school is, file for file, what the last trial of that course put there.</summary>
    private bool IsOwnTrial(string id, string installed) => File.Exists(Trial(id)) && File.ReadAllText(Trial(id)).Trim() == CourseFingerprint.Of(installed);

    private string Trial(string id) => trials.File(id);
}
