using PositiveRate.Exams;
using PositiveRate.Grader;

namespace PositiveRate.Courses;

/// <summary>One JSON file of a course package, or one folder of them.</summary>
/// <param name="Path">The path within the course's folder. A folder of files is written with a star: <c>lessons/*.json</c>.</param>
/// <param name="Type">The type <see cref="CoursePackage"/> reads the file as.</param>
/// <param name="Required">Every course has it. A folder is never required: a course may have no exam, and one without a flown lesson has no exercise.</param>
public sealed record CourseFileKind(string Path, Type Type, bool Required = false);

/// <summary>
/// The JSON files a course package is made of, for whoever describes or writes a course. It lists what <see cref="CoursePackage"/> reads:
/// a file added there is added here, and <c>CourseLayoutTests</c> fails when one of our courses holds a file this does not name.
/// Pictures and the voice folders are not JSON and are not here (<see cref="CourseFiles"/>, <see cref="LineAudio"/>).
/// </summary>
public static class CourseLayout
{
    public static IReadOnlyList<CourseFileKind> Files { get; } =
    [
        new(CoursePackage.ManifestFile, typeof(CourseManifest), Required: true),
        new("course.json", typeof(Course), Required: true),
        new("lessons/*.json", typeof(Lesson)),
        new("exercises/*.json", typeof(ExerciseSpec)),
        new("exams/*.json", typeof(Exam)),
        new("entries.json", typeof(Dictionary<string, TaskSpec>)),
        new("variables.json", typeof(List<CourseVariable>)),
        new("checklists.json", typeof(CourseChecklists)),
        new("reference.json", typeof(CoursePage)),
        new("theory.json", typeof(List<TheoryTopic>)),
    ];

    /// <summary>Null for a path a course does not hold as JSON.</summary>
    public static CourseFileKind? Find(string path) => path.Contains('\\') ? null : Files.FirstOrDefault(kind =>
        kind.Path.EndsWith("/*.json", StringComparison.Ordinal)
            ? path.StartsWith(kind.Path[..^6], StringComparison.Ordinal) && path.EndsWith(".json", StringComparison.Ordinal) && path.IndexOf('/', kind.Path.Length - 6) < 0
            : path == kind.Path);
}
