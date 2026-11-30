using Xunit;

namespace PositiveRate.Authoring.Tests;

/// <summary>The lessons of a course being worked on, as its outline adds and removes them: every start is read by the school's reader.</summary>
public sealed class DraftLessonsTests : IDisposable
{
    private static readonly IReadOnlySet<string> NoLines = new HashSet<string>();
    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-lessons-" + Guid.NewGuid().ToString("N"));
    private readonly DraftFolders _folders;
    private readonly DraftFiles _files;
    private readonly DraftLessons _lessons;

    public DraftLessonsTests()
    {
        _folders = new DraftFolders(new Place(_root));
        _files = new DraftFiles(_folders, new DraftHistory(_folders));
        _lessons = new DraftLessons(_folders, _files);
        CourseTemplate.WriteTo(Path.Combine(_root, "mine"));
        ManifestFile.In(Path.Combine(_root, "mine"))!.Set("id", "mine").Save();
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void The_outline_names_every_lesson_and_says_which_are_flown()
    {
        Assert.Equal(
            [new LessonSummary("before-you-fly", "Before you fly", "ground", false), new LessonSummary("straight-and-level", "Straight and level", "maneuver", true)],
            _lessons.All("mine"));
    }

    [Fact]
    public void A_lesson_of_every_kind_starts_as_something_a_school_reads()
    {
        foreach (var kind in DraftLessons.Kinds) _lessons.Add("mine", new AddLessonRequest($"new-{kind}", $"A \"{kind}\" lesson", kind, "first-section"));

        var read = CourseReader.Read(_folders.Existing("mine"));
        Assert.Null(read.Refused?.Problem);
        Assert.Equal(2 + DraftLessons.Kinds.Count, read.Course!.Curriculum.Lessons.Count);
        Assert.Equal(2, read.Course.All.Count);
        Assert.Equal(["before-you-fly", "straight-and-level", .. DraftLessons.Kinds.Select(k => $"new-{k}")], read.Course.Curriculum.Course.Stages[0].Sections[0].Lessons);
        Assert.Contains(new LessonSummary("new-flown", "A \"flown\" lesson", "maneuver", true), _lessons.All("mine"));
    }

    [Theory]
    [InlineData("straight-and-level", "Taken", "flown", "first-section", 409)]
    [InlineData("Not An Id", "Title", "flown", "first-section", 400)]
    [InlineData("fine", "", "flown", "first-section", 400)]
    [InlineData("fine", "Title", "unknown", "first-section", 400)]
    [InlineData("fine", "Title", "flown", "no-such-section", 400)]
    public void A_lesson_that_cannot_be_added_changes_nothing(string id, string title, string kind, string section, int status)
    {
        var before = File.ReadAllText(Path.Combine(_folders.Existing("mine"), "course.json"));

        Assert.Equal(status, Assert.Throws<AuthoringException>(() => _lessons.Add("mine", new AddLessonRequest(id, title, kind, section))).StatusCode);
        Assert.Equal(before, File.ReadAllText(Path.Combine(_folders.Existing("mine"), "course.json")));
        Assert.Equal(2, _lessons.All("mine").Count);
    }

    [Fact]
    public void A_lesson_taken_out_leaves_its_section_and_takes_its_exercise_with_it_and_comes_back_by_undo()
    {
        _lessons.Remove("mine", "straight-and-level");

        var read = CourseReader.Read(_folders.Existing("mine"));
        Assert.Null(read.Refused?.Problem);
        Assert.Equal(["before-you-fly"], read.Course!.Curriculum.Course.Stages[0].Sections[0].Lessons);
        Assert.Empty(read.Course.All);
        Assert.Equal(404, Assert.Throws<AuthoringException>(() => _lessons.Remove("mine", "straight-and-level")).StatusCode);

        // Three files were touched, so three steps back.
        for (var i = 0; i < 3; i++) Assert.NotNull(_files.Undo("mine"));
        Assert.Equal(2, CourseReader.Read(_folders.Existing("mine")).Course!.Curriculum.Lessons.Count);
    }

    private sealed class Place(string folder) : IDraftPlace
    {
        public string Folder => folder;
    }
}
