using System.Collections.Concurrent;
using System.Text.Json;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>How the student likes the school to behave, the same on every device they open it on.</summary>
public sealed record StudentPreferences(
    // Lessons open one at a time, as each earlier one is done.
    bool LockLessons = true,
    // The student has seen the getting started guide.
    bool Welcomed = false,
    // A recording ends a little after everything in it is done.
    bool AutoEnd = false,
    // The student has dismissed the guide to a first recording shown on a flown lesson's page.
    bool FirstFlightGuideSeen = false,
    // The instructor says which target to fix when one is missed for a few seconds.
    bool Cues = true,
    // Lessons show only passed or not passed, without the levels above a pass.
    bool HideMastery = false,
    // The course the Flight plan, Practice, and Home show. Null until they choose: the first installed course is shown.
    string? ActiveCourse = null,
    // The name on a course's certificate. Null until they give one.
    string? PilotName = null);

/// <summary>
/// Done maps each done lesson of the course to when it was marked. Course is null only when no course is installed.
/// </summary>
public sealed record StudentState(string? Course, IReadOnlyDictionary<string, DateTimeOffset> Done, StudentPreferences Preferences);

/// <summary>At is for a lesson that was done earlier than now. Null: the lesson is done now.</summary>
public sealed record LessonDoneRequest(bool Done, DateTimeOffset? At = null);

/// <summary>
/// Each student's progress and preferences. The server keeps them, so every device shows the same,
/// and each change raises a version that the live state carries, so the other devices know to read again.
/// </summary>
public sealed class StudentService(IStudentStore store, CourseLibrary library, ShownCourses shown, LiveFlights live, TimeProvider time)
{
    private readonly ConcurrentDictionary<string, int> _versions = new();
    private int _forEveryone;

    /// <summary>The longest name a certificate takes.</summary>
    public const int MaxPilotName = 60;

    public int Version(string userId) => _versions.GetValueOrDefault(userId) + Volatile.Read(ref _forEveryone);

    /// <summary>
    /// Tells every device of every student that a course was added, replaced, or removed.
    /// A device showing a course that is gone then finds the student in another, and starts again in it.
    /// </summary>
    public void CoursesChanged() => Interlocked.Increment(ref _forEveryone);

    public StudentState Get(string userId)
    {
        var course = ActiveCourse(userId);
        return new StudentState(course, course is null ? new Dictionary<string, DateTimeOffset>() : store.DoneLessons(userId, course), Preferences(userId));
    }

    /// <summary>The course they chose while it is installed and shown (<see cref="ShownCourses"/>), otherwise the first shown. Null when there is none.</summary>
    public string? ActiveCourse(string userId) =>
        Preferences(userId).ActiveCourse is { } chosen && shown.Shows(chosen) ? chosen : shown.All.FirstOrDefault()?.Id;

    public StudentPreferences Preferences(string userId) =>
        store.GetPreferences(userId) is { } saved ? JsonSerializer.Deserialize<StudentPreferences>(saved, ProtocolInfo.Json)! : new StudentPreferences();

    public StudentState SetDone(string userId, string courseId, string lessonId, LessonDoneRequest request)
    {
        var curriculum = library.Require(courseId).Curriculum;
        if (!curriculum.Has(lessonId)) throw new NotFoundException();
        if (request.Done && curriculum.Lessons.Any(l => l.Id == lessonId && l.Exam is not null))
            throw new ConflictException("This lesson is done by passing its exam.");

        if (request.Done) store.MarkLessonDone(userId, courseId, lessonId, request.At ?? time.GetUtcNow());
        else store.UnmarkLessonDone(userId, courseId, lessonId);
        return Changed(userId);
    }

    /// <summary>For a lesson the student earned, such as by passing its exam: unlike <see cref="SetDone"/>, nothing is checked.</summary>
    public StudentState Complete(string userId, string courseId, string lessonId, DateTimeOffset at)
    {
        store.MarkLessonDone(userId, courseId, lessonId, at);
        return Changed(userId);
    }

    /// <exception cref="InvalidRequestException">The course chosen isn't installed.</exception>
    /// <exception cref="ConflictException">Another course is chosen while an exercise is being recorded.</exception>
    public StudentState SavePreferences(string userId, StudentPreferences preferences)
    {
        if (preferences.ActiveCourse != Preferences(userId).ActiveCourse)
        {
            if (preferences.ActiveCourse is { } chosen && !shown.Shows(chosen)) throw new InvalidRequestException("That course isn't installed.");
            if (live.ForUser(userId)?.IsRecording == true) throw new ConflictException("End the exercise in progress before changing course.");
        }

        if (preferences.PilotName is { Length: > MaxPilotName }) throw new InvalidRequestException($"A name on a certificate is at most {MaxPilotName} characters.");
        preferences = preferences with { PilotName = string.IsNullOrWhiteSpace(preferences.PilotName) ? null : preferences.PilotName.Trim() };

        store.SavePreferences(userId, JsonSerializer.Serialize(preferences, ProtocolInfo.Json));
        return Changed(userId);
    }

    /// <summary>Tells every device of the student's that their progress or preferences changed.</summary>
    public StudentState Changed(string userId)
    {
        _versions.AddOrUpdate(userId, 1, (_, version) => version + 1);
        return Get(userId);
    }
}
