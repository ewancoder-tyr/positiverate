using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PositiveRate.Grader;

namespace PositiveRate.Server;

/// <summary>A course folder the school could not take, and why. Place says which of the school's course folders it lies in (<see cref="CoursePlaces"/>).</summary>
public sealed record RefusedFolder(string Folder, string Problem, string Place);

/// <summary>The school's two course folders, as the API says them.</summary>
public static class CoursePlaces
{
    /// <summary>The courses folder beside the program (<c>Courses:Dir</c>).</summary>
    public const string Main = "main";

    /// <summary>The additional folder, anywhere on the computer (<c>Courses:ExtraDir</c>), when one is set.</summary>
    public const string Extra = "extra";
}

/// <summary>
/// One of the school's course folders. TakesNew says a course added through the school is written here. Exists is false for a folder that is
/// not there now, such as one on a drive that is not attached. Writable is false for a folder the school only reads, such as the courses inside
/// an AppImage (<c>Courses:DirReadOnly</c>).
/// </summary>
public sealed record CourseFolder(string Place, string Path, bool TakesNew, bool Exists, bool Writable);

/// <summary>A second copy of a course, found in the other course folder under the same id. It is read and whole, but not the one taught.</summary>
public sealed record CourseCopy(string Place, int Version, string Title);

/// <summary>
/// The courses of this school: one folder each, in the courses folder beside the program and, when one is set, in an additional folder
/// anywhere on the computer. The two are read as one list, and a course is the same in either.
/// Each course is checked alone (<see cref="CourseReader"/>), so one that is wrong is refused and the others are taught as usual.
/// The same id in both folders is never settled silently: the higher version is taught, the main folder's when they are equal, and the other
/// copy is reported (<see cref="Duplicate"/>) for the page to warn about.
/// The main folder can be read-only (<c>Courses:DirReadOnly</c>, which a launcher such as the AppImage's sets). Then a copy of the same id
/// in the additional folder stands in for a course there, whatever its version, with no warning (<see cref="Covered"/>): it is how such a
/// course is updated, replaced, or given a voice. Removing one there is written down instead of moving its folder (<see cref="HiddenCourses"/>).
/// Everything read at one time is one <see cref="Contents"/>, swapped whole on <see cref="Reload"/>, so whoever asks sees the courses
/// before a reload or after it, never half of each.
/// </summary>
public sealed partial class CourseLibrary
{
    /// <summary>Everything read from the folders at one time. Never changed once made.</summary>
    /// <param name="Places">The folder each taught course lies in, by its id.</param>
    /// <param name="Duplicates">The copy of a course that is not taught, by its id.</param>
    /// <param name="Covered">The copy in the read-only folder that a writable copy stands in for, by its id.</param>
    /// <param name="Hidden">The courses of the read-only folder that the student removed.</param>
    private sealed record Contents(
        SortedDictionary<string, CoursePackage> Courses, IReadOnlyDictionary<string, string> Places, IReadOnlyDictionary<string, CourseCopy> Duplicates,
        IReadOnlyDictionary<string, CourseCopy> Covered, IReadOnlyList<HiddenCourse> Hidden, IReadOnlyList<RefusedFolder> Refused, IReadOnlySet<string> Prompts);

    private readonly Lock _reading = new();
    private readonly ILogger? _log;
    private volatile Contents _now;

    public CourseLibrary(IConfiguration config, IWebHostEnvironment env, ILogger<CourseLibrary> log)
        : this(
            Path.GetFullPath(config["Courses:Dir"] ?? throw new InvalidOperationException("Courses:Dir is required."), env.ContentRootPath),
            config["Courses:ExtraDir"] is { Length: > 0 } extra ? Path.GetFullPath(extra, env.ContentRootPath) : null,
            log,
            config.GetValue("Courses:DirReadOnly", false))
    {
    }

    /// <param name="extra">The additional folder, anywhere. Left out, or the main folder again, there is none.</param>
    public CourseLibrary(string main, string? extra = null, ILogger? log = null, bool mainReadOnly = false)
    {
        MainFolder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(main));
        ExtraFolder = extra is null ? null : Path.TrimEndingDirectorySeparator(Path.GetFullPath(extra));
        if (ExtraFolder == MainFolder) ExtraFolder = null;
        MainReadOnly = mainReadOnly;
        _log = log;
        _now = Read();
    }

    public string MainFolder { get; }

    /// <summary>Null when none is set.</summary>
    public string? ExtraFolder { get; }

    /// <summary>The additional folder is always written.</summary>
    public bool MainReadOnly { get; }

    public bool IsWritable(string place) => place == CoursePlaces.Extra ? ExtraFolder is not null : place == CoursePlaces.Main && !MainReadOnly;

    /// <summary>
    /// The folder a course added, replaced, hidden, or given a voice through the school is written to: the one for new courses, when the school
    /// may write it. Null when it may write none: a read-only main folder and no additional one.
    /// </summary>
    public string? WritableFolder => IsWritable(NewCoursesPlace) ? FolderOf(NewCoursesPlace) : null;

    /// <summary>Where a course added through the school is written: the additional folder when one is set, otherwise the main one.</summary>
    public string NewCoursesPlace => ExtraFolder is null ? CoursePlaces.Main : CoursePlaces.Extra;

    /// <summary>The main one, then the additional one when it is set.</summary>
    public IReadOnlyList<CourseFolder> Folders =>
    [
        .. new[] { (Place: CoursePlaces.Main, Path: MainFolder), (Place: CoursePlaces.Extra, Path: ExtraFolder) }
            .Where(folder => folder.Path is not null)
            .Select(folder => new CourseFolder(folder.Place, folder.Path!, folder.Place == NewCoursesPlace && IsWritable(folder.Place), Directory.Exists(folder.Path), IsWritable(folder.Place))),
    ];

    /// <summary>Null for the additional folder when none is set, and for a name that is neither.</summary>
    public string? FolderOf(string place) => place switch
    {
        CoursePlaces.Main => MainFolder,
        CoursePlaces.Extra => ExtraFolder,
        _ => null,
    };

    /// <summary>
    /// Reads the folders again and takes what is found in place of what was known, at once. Whoever holds a course or an exercise from before
    /// keeps a whole one: a recording that is running is graded to its end by the exercise it began with.
    /// </summary>
    public void Reload()
    {
        lock (_reading) _now = Read();
    }

    private Contents Read()
    {
        var read = new List<(string Place, CoursePackage Course)>();
        var refused = new List<RefusedFolder>();
        var hidden = new List<HiddenCourse>();
        var hiddenNames = MainReadOnly ? HiddenCourses.Read(WritableFolder) : new HashSet<string>();
        foreach (var place in new[] { CoursePlaces.Main, CoursePlaces.Extra })
        {
            foreach (var folder in CourseFolders(FolderOf(place)))
            {
                var reading = CourseReader.Read(folder);
                // Only a folder the school can't move is ever hidden: in a writable one, removing a course moves it aside.
                if (!IsWritable(place) && hiddenNames.Contains(Path.GetFileName(folder)))
                {
                    hidden.Add(new HiddenCourse(Path.GetFileName(folder), place, reading.Course?.Manifest.Title, reading.Course?.Manifest.Version));
                    continue;
                }

                if (reading.Refused is { } wrong) refused.Add(new RefusedFolder(wrong.Folder, wrong.Problem, place));
                if (reading.Course is { } course) read.Add((place, course));
            }
        }

        var courses = new SortedDictionary<string, CoursePackage>(StringComparer.Ordinal);
        var places = new Dictionary<string, string>(StringComparer.Ordinal);
        var duplicates = new Dictionary<string, CourseCopy>(StringComparer.Ordinal);
        var covered = new Dictionary<string, CourseCopy>(StringComparer.Ordinal);
        var prompts = new HashSet<string>(EngineLines.All);
        foreach (var copies in read.GroupBy(copy => copy.Course.Id, StringComparer.Ordinal))
        {
            // A copy the school writes stands in for one it only reads. Otherwise the higher version is taught, and the main folder's when they
            // are equal: it was read first, and the order keeps it first among equals.
            var ordered = copies.OrderByDescending(copy => IsWritable(copy.Place)).ThenByDescending(copy => copy.Course.Manifest.Version).ToList();
            var taught = ordered[0];
            courses.Add(copies.Key, taught.Course);
            places.Add(copies.Key, taught.Place);
            prompts.UnionWith(taught.Course.Prompts);
            if (ordered.Count == 1) continue;

            var other = ordered[1];
            var copy = new CourseCopy(other.Place, other.Course.Manifest.Version, other.Course.Manifest.Title);
            if (IsWritable(taught.Place) && !IsWritable(other.Place))
            {
                covered.Add(copies.Key, copy);
                continue;
            }

            duplicates.Add(copies.Key, copy);
            if (_log is not null) LogDuplicate(_log, copies.Key, taught.Course.Manifest.Version, taught.Course.Folder, other.Course.Manifest.Version, other.Course.Folder);
        }

        foreach (var course in refused) if (_log is not null) LogRefused(_log, course.Folder, course.Problem);
        return new Contents(
            courses, places, duplicates, covered, [.. hidden.OrderBy(h => h.Id, StringComparer.Ordinal)],
            [.. refused.OrderBy(r => r.Folder, StringComparer.Ordinal).ThenBy(r => r.Place, StringComparer.Ordinal)], prompts);
    }

    /// <summary>
    /// The course folders of one place, by name. A folder whose name begins with a dot is not a course (an install in progress is kept in one),
    /// and neither is what a system or a zip tool leaves behind (<see cref="CourseJunk"/>).
    /// </summary>
    private static IEnumerable<string> CourseFolders(string? root) =>
        root is not null && Directory.Exists(root)
            ? Directory.GetDirectories(root).Where(folder => !Path.GetFileName(folder).StartsWith('.') && !CourseJunk.Is(Path.GetFileName(folder))).Order(StringComparer.Ordinal)
            : [];

    /// <summary>Which folder the course being taught lies in (<see cref="CoursePlaces"/>). Null when no such course is installed.</summary>
    public string? PlaceOf(string courseId) => _now.Places.GetValueOrDefault(courseId);

    /// <summary>The other copy of a course, in the other folder, which is not taught. Null when there is only one.</summary>
    public CourseCopy? Duplicate(string courseId) => _now.Duplicates.GetValueOrDefault(courseId);

    /// <summary>
    /// The copy of a course in the read-only folder that the copy being taught, in the folder the school writes, stands in for. Null when there
    /// is none. Removing the course takes away both: the one taught is moved aside, this one is hidden.
    /// </summary>
    public CourseCopy? Covered(string courseId) => _now.Covered.GetValueOrDefault(courseId);

    /// <summary>The courses of the read-only folder that the student removed, in the order of their ids.</summary>
    public IReadOnlyList<HiddenCourse> Hidden => _now.Hidden;

    /// <summary>The installed courses, in the order of their ids.</summary>
    public IReadOnlyCollection<CoursePackage> Courses => _now.Courses.Values;

    /// <summary>The installed courses as a list shows them (<see cref="CourseOrder"/>). The first is the course of a student who has chosen none.</summary>
    public IEnumerable<CoursePackage> Listed => _now.Courses.Values.Listed();

    public IReadOnlyList<RefusedFolder> Refused => _now.Refused;

    public CoursePackage? Find(string courseId) => _now.Courses.GetValueOrDefault(courseId);

    /// <exception cref="NotFoundException">No such course is installed.</exception>
    public CoursePackage Require(string courseId) => Find(courseId) ?? throw new NotFoundException();

    /// <summary>How a recording's exercise is graded today. Null when its course or its exercise is gone.</summary>
    public ExerciseSpec? SpecOf(Attempt attempt) => Find(attempt.CourseId)?.Find(attempt.ExerciseId);

    /// <summary>Whether a text is something the instructor says, in any course. Only these are turned into speech, so the endpoint can't be used to synthesize arbitrary text.</summary>
    public bool IsPrompt(string text) => _now.Prompts.Contains(text);

    /// <summary>
    /// The fallback audio of a line that a course other than the one being flown carries: the same words sound the same.
    /// Null when no other course has any.
    /// </summary>
    /// <param name="exceptCourseId">The course being flown, whose own folders were asked already. Null when no course is known.</param>
    /// <param name="fileName">The line as <see cref="LineAudio.FileName"/> names it.</param>
    public (string File, string CourseId)? OtherAudio(string? exceptCourseId, string fileName)
    {
        foreach (var course in _now.Courses.Values.Where(course => course.Id != exceptCourseId))
            if (course.FallbackAudio(fileName) is { } file) return (file, course.Id);
        return null;
    }

    /// <summary>
    /// A line as another installed course's voice of the same name says it: the same words in the same voice sound the same, so a course
    /// that has no recording of a line takes it from one that has. Null when no other course has the voice, or the line in it.
    /// </summary>
    /// <param name="exceptCourseId">The course being flown, whose own voice was asked already. Null when no course is known.</param>
    public (string File, string CourseId)? OtherVoice(string? exceptCourseId, string? voiceId, string fileName)
    {
        foreach (var course in _now.Courses.Values.Where(course => course.Id != exceptCourseId))
            if (course.Audio(voiceId, fileName) is { } file) return (file, course.Id);
        return null;
    }

    /// <summary>The voices of every installed course, each once, called as the first course that names it calls it.</summary>
    /// <param name="firstCourseId">The course whose names for its voices come first. Null when no course is known.</param>
    public IReadOnlyList<CourseVoiceInfo> Voices(string? firstCourseId) =>
        [.. _now.Courses.Values.OrderBy(course => course.Id != firstCourseId).SelectMany(course => course.Voices)
            .GroupBy(voice => voice.Id, StringComparer.Ordinal)
            .Select(same => same.FirstOrDefault(voice => voice.Label != voice.Id) ?? same.First())];

    /// <summary>Everything the instructor can say, in any course, as it is shown.</summary>
    public IReadOnlyCollection<string> Prompts => _now.Prompts;

    [LoggerMessage(Level = LogLevel.Warning, Message = "The course '{Id}' is installed twice. Version {Version} in '{Folder}' is taught; version {OtherVersion} in '{OtherFolder}' is not used.")]
    private static partial void LogDuplicate(ILogger log, string id, int version, string folder, int otherVersion, string otherFolder);

    [LoggerMessage(Level = LogLevel.Error, Message = "The course in '{Folder}' is refused: {Problem}")]
    private static partial void LogRefused(ILogger log, string folder, string problem);
}
