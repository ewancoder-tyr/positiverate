using Xunit;

namespace PositiveRate.Courses.Tests;

public sealed class CourseLayoutTests
{
    private static readonly string[] OurCourses = [.. Directory.GetDirectories(Checkout.CoursesDir).Where(folder => File.Exists(Path.Combine(folder, CoursePackage.ManifestFile)))];

    /// <summary>The JSON files a course is written in. What a voice's folder holds beside its audio is the voice's, not the course's.</summary>
    private static IEnumerable<string> JsonFiles(string course) =>
        Directory.GetFiles(course, "*.json", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(course, file).Replace('\\', '/'))
            .Where(file => !file.StartsWith(LineAudio.Folder + "/", StringComparison.Ordinal));

    [Fact]
    public void Every_json_file_of_our_courses_is_a_kind_of_file_the_layout_names()
    {
        Assert.NotEmpty(OurCourses);
        Assert.All(OurCourses.SelectMany(JsonFiles), file => Assert.NotNull(CourseLayout.Find(file)));
    }

    [Fact]
    public void Every_kind_of_file_the_layout_names_is_in_one_of_our_courses()
    {
        var found = OurCourses.SelectMany(JsonFiles).Select(file => CourseLayout.Find(file)!.Path).ToHashSet();

        Assert.All(CourseLayout.Files, kind => Assert.Contains(kind.Path, found));
    }

    [Theory]
    [InlineData("manifest.json", "manifest.json")]
    [InlineData("lessons/short-field.json", "lessons/*.json")]
    [InlineData("exams/stage-01.json", "exams/*.json")]
    [InlineData("lessons/deeper/short-field.json", null)]
    [InlineData("lessons/short-field.txt", null)]
    [InlineData("images/manifest.json", null)]
    [InlineData("notes.json", null)]
    public void A_path_is_matched_to_its_kind_of_file(string path, string? kind) => Assert.Equal(kind, CourseLayout.Find(path)?.Path);
}
