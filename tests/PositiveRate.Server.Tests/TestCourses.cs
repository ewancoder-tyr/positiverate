using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>Copies of our courses for the tests that install, publish, replace, or voice a course: a real course under another id or version.</summary>
public static class TestCourses
{
    /// <summary>
    /// The folder of the three-line course, a fixture of the tests and no course of the school: two short level-flight exercises that say three
    /// lines between them, without instructor characters. For the tests that name every line a course says, which none of ours allows.
    /// </summary>
    public static string ThreeLines => Path.Combine(TestSchool.Checkout(), "tests", "fixtures", "courses", "test");

    /// <summary>
    /// Copies a course into a folder named by its id inside <paramref name="into"/>, under another id and version when given, without the
    /// voice folders it carries in the checkout: a test adds its own.
    /// </summary>
    /// <returns>The copy's folder.</returns>
    public static string Copy(CoursePackage course, string into, string? id = null, int? version = null)
    {
        var folder = Path.Combine(into, id ?? course.Id);
        foreach (var file in Directory.GetFiles(course.Folder, "*", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(course.Folder, file);
            if (path.StartsWith("voice", StringComparison.Ordinal)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, path))!);
            File.Copy(file, Path.Combine(folder, path));
        }

        if (id is not null) Change(folder, "manifest.json", $"\"id\": \"{course.Id}\"", $"\"id\": \"{id}\"");
        if (version is not null) Change(folder, "manifest.json", $"\"version\": {course.Manifest.Version},", $"\"version\": {version},");
        return folder;
    }

    /// <summary>Changes one piece of a course's file for another. The piece must be there, or the test would change nothing.</summary>
    public static void Change(string folder, string file, string from, string to)
    {
        var path = Path.Combine(folder, file);
        var text = File.ReadAllText(path);
        Assert.Contains(from, text, StringComparison.Ordinal);
        File.WriteAllText(path, text.Replace(from, to, StringComparison.Ordinal));
    }
}
