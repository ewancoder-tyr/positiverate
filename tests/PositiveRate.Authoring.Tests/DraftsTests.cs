using System.IO.Compression;
using Xunit;

namespace PositiveRate.Authoring.Tests;

/// <summary>The constructor against a host that is nothing but two folders: no school, no server, no sim.</summary>
public sealed class DraftsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-authoring-" + Guid.NewGuid().ToString("N"));
    private readonly FakeHost _host;
    private readonly DraftFolders _folders;
    private readonly DraftCreator _creator;
    private readonly Drafts _drafts;
    private readonly DraftState _state;
    private readonly DraftFiles _files;
    private readonly DraftHistory _history;

    public DraftsTests()
    {
        _host = new FakeHost(Path.Combine(_root, "school"));
        _folders = new DraftFolders(new Place(Path.Combine(_root, "drafts")));
        _state = new DraftState(_folders);
        _history = new DraftHistory(_folders);
        _files = new DraftFiles(_folders, _history);
        _creator = new DraftCreator(_folders, _host, _state, _history);
        _drafts = new Drafts(_folders, _host, _state, _history);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_new_course_starts_from_the_template_and_a_school_reads_it()
    {
        Assert.Equal("my-course", _creator.Start(new StartDraftRequest(Id: "my-course", Title: "My course")));

        var draft = _drafts.Get("my-course");
        Assert.Null(draft.Problem);
        Assert.Equal(("My course", 1, true), (draft.Title, draft.Version, draft.Unfinished));
        Assert.Equal((1, 2, 1), (draft.Stages, draft.Lessons, draft.Exercises));
        Assert.Null(draft.ClonedFrom);
        Assert.Null(draft.InSchool);
        Assert.Equal(["my-course"], _drafts.All().Select(d => d.Id));
        // The template says what it needs and no more: a school one format behind the latest still reads it.
        Assert.True(CourseFormat.Needed(new CoursePackage(_folders.Existing("my-course")).Manifest) < CourseFormat.Current);
    }

    [Fact]
    public void A_copy_of_a_course_is_a_new_course_that_names_what_it_was_copied_from_and_carries_every_file()
    {
        var source = _host.Install("original", version: 4);
        Directory.CreateDirectory(Path.Combine(source, "voice-fallback"));
        File.WriteAllBytes(Path.Combine(source, "voice-fallback", "0123.mp3"), [1, 2, 3]);
        File.WriteAllText(Path.Combine(source, ".DS_Store"), "left by a Mac");

        _creator.Start(new StartDraftRequest(From: "original", Id: "mine"));

        var draft = _drafts.Get("mine");
        Assert.Null(draft.Problem);
        Assert.Equal(("Copy of Original", 1, true), (draft.Title, draft.Version, draft.Unfinished));
        Assert.Equal(new CourseOrigin("original", 4), draft.ClonedFrom);
        // The copy is its maker's to answer for: it does not keep the author of what it was copied from.
        Assert.Equal("Somebody", ManifestFile.In(source)!.Text("author"));
        Assert.Equal("", ManifestFile.In(_folders.Existing("mine"))!.Text("author"));
        _creator.Start(new StartDraftRequest(From: "original", Id: "signed", Author: " A. Pilot "));
        Assert.Equal("A. Pilot", ManifestFile.In(_folders.Existing("signed"))!.Text("author"));
        var copy = _folders.Existing("mine");
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(copy, "voice-fallback", "0123.mp3")));
        Assert.False(File.Exists(Path.Combine(copy, ".DS_Store")));
        Assert.Equal(CourseFormat.ClonedFrom, new CoursePackage(copy).Manifest.Format);
        Assert.Equal(4, new CoursePackage(source).Manifest.Version);
    }

    [Fact]
    public void A_course_opened_to_be_changed_keeps_its_id_its_version_and_everything_else()
    {
        var source = _host.Install("original", version: 4);

        Assert.Equal("original", _creator.Start(new StartDraftRequest(From: "original")));

        var draft = _drafts.Get("original");
        Assert.Equal(("Original", 4, false, 4), (draft.Title, draft.Version, draft.Unfinished, draft.InSchool));
        Assert.Null(draft.ClonedFrom);
        Assert.Equal(File.ReadAllText(Path.Combine(source, "manifest.json")), File.ReadAllText(Path.Combine(_folders.Existing("original"), "manifest.json")));
    }

    [Theory]
    [InlineData(null, "Shouting", 400)]
    [InlineData(null, "../escape", 400)]
    [InlineData(null, ".work-1", 400)]
    [InlineData(null, null, 400)]
    [InlineData("nothing", "mine", 400)]
    [InlineData(null, "original", 409)]
    [InlineData("original", "taken", 409)]
    public void A_start_that_is_refused_says_why_and_leaves_nothing(string? from, string? id, int status)
    {
        _host.Install("original", version: 1);
        _host.Install("taken", version: 1);

        Assert.Equal(status, Assert.Throws<AuthoringException>(() => _creator.Start(new StartDraftRequest(from, id))).StatusCode);
        Assert.Empty(_drafts.All());
        Assert.False(Directory.Exists(Path.Combine(_root, "drafts")) && Directory.EnumerateFileSystemEntries(Path.Combine(_root, "drafts")).Any());
    }

    [Fact]
    public void A_course_is_not_started_twice_and_a_title_has_a_length()
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));

        Assert.Equal(409, Assert.Throws<AuthoringException>(() => _creator.Start(new StartDraftRequest(Id: "mine"))).StatusCode);
        Assert.Equal(400, Assert.Throws<AuthoringException>(() => _creator.Start(new StartDraftRequest(Id: "other", Title: new string('a', DraftCreator.LongestTitle + 1)))).StatusCode);
    }

    [Fact]
    public void A_course_with_a_mistake_is_still_listed_and_says_what_a_school_would_say()
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));
        File.Delete(Path.Combine(_folders.Existing("mine"), "exercises", "straight-and-level.json"));

        var draft = _drafts.Get("mine");
        Assert.Contains("straight-and-level", draft.Problem, StringComparison.Ordinal);
        Assert.Null(draft.Lessons);

        // Even a manifest that is not JSON leaves the course listed, by its id, to be mended or deleted.
        File.WriteAllText(Path.Combine(_folders.Existing("mine"), "manifest.json"), "{ not json");
        Assert.Equal(new DraftSummary("mine", "mine", null, false), Assert.Single(_drafts.All()));
        Assert.NotNull(_drafts.Get("mine").Problem);
    }

    [Fact]
    public void Deleting_a_course_being_worked_on_leaves_the_schools_copy()
    {
        var source = _host.Install("original", version: 1);
        _creator.Start(new StartDraftRequest(From: "original"));

        _drafts.Delete("original");

        Assert.Empty(_drafts.All());
        Assert.True(File.Exists(Path.Combine(source, "manifest.json")));
        Assert.Equal(404, Assert.Throws<AuthoringException>(() => _drafts.Get("original")).StatusCode);
        Assert.Equal(404, Assert.Throws<AuthoringException>(() => _drafts.Delete("../school/original")).StatusCode);
    }

    [Fact]
    public async Task A_course_is_tried_only_when_a_school_would_take_it()
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));
        var trial = new DraftTrial(_folders, _host, _state);

        await trial.TryAsync("mine", CancellationToken.None);
        Assert.Equal([_folders.Existing("mine")], _host.Tried);

        File.Delete(Path.Combine(_folders.Existing("mine"), "course.json"));
        var refused = await Assert.ThrowsAsync<AuthoringException>(() => trial.TryAsync("mine", CancellationToken.None));
        Assert.Contains("course.json", refused.Message, StringComparison.Ordinal);
        Assert.Single(_host.Tried);

        // A host without a school, such as a public site, is never asked.
        _host.Abilities = new HostAbilities(false, false, false);
        Assert.Equal(409, (await Assert.ThrowsAsync<AuthoringException>(() => trial.TryAsync("mine", CancellationToken.None))).StatusCode);
    }

    [Fact]
    public void A_course_being_worked_on_is_exported_as_the_archive_a_school_takes()
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));

        using (var archive = new DraftArchive(_folders, TimeProvider.System).Of("mine"))
        {
            var file = Path.Combine(_root, "mine.zip");
            using (var saved = File.Create(file)) archive.CopyTo(saved);
            var unpacked = CourseArchive.Unpack(file, Path.Combine(_root, "unpacked"));
            Assert.NotNull(CourseReader.Read(unpacked.Folder!).Course);
            using var zip = ZipFile.OpenRead(file);
            Assert.All(zip.Entries, entry => Assert.StartsWith("mine/", entry.FullName, StringComparison.Ordinal));
        }

        // Nothing of the export is left among the courses being worked on.
        Assert.Equal(["mine"], Directory.EnumerateFileSystemEntries(Path.Combine(_root, "drafts")).Select(Path.GetFileName));
    }

    [Fact]
    public async Task Only_publishing_changes_a_version_and_each_publishing_gives_the_next()
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));
        var trial = new DraftTrial(_folders, _host, _state);

        // Tried and saved as a file any number of times: still version 1, never published.
        await trial.TryAsync("mine", CancellationToken.None);
        await trial.TryAsync("mine", CancellationToken.None);
        new DraftArchive(_folders, TimeProvider.System).Of("mine").Dispose();
        Assert.Equal((1, null, 1), (_drafts.Get("mine").Version, _drafts.Get("mine").Published, _drafts.Get("mine").NextVersion));

        // The first publishing is the version the course has; each one after is the next.
        Assert.Equal(1, await trial.PublishAsync("mine", CancellationToken.None));
        Assert.Equal((1, 1, 2), (_drafts.Get("mine").Version, _drafts.Get("mine").Published, _drafts.Get("mine").NextVersion));
        Assert.Equal(2, await trial.PublishAsync("mine", CancellationToken.None));
        await trial.TryAsync("mine", CancellationToken.None);
        Assert.Equal(3, await trial.PublishAsync("mine", CancellationToken.None));
        Assert.Equal(3, _drafts.Get("mine").Version);
        Assert.Equal(3, _host.Published.Count);

        // A publishing the host refuses leaves the version as it was.
        _host.Refuse = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => trial.PublishAsync("mine", CancellationToken.None));
        Assert.Equal((3, 3), (_drafts.Get("mine").Version, _drafts.Get("mine").Published));
    }

    [Fact]
    public async Task A_course_opened_as_it_is_is_published_as_the_version_after_the_one_it_had()
    {
        _host.Install("original", version: 4);
        _creator.Start(new StartDraftRequest(From: "original"));

        Assert.Equal((4, 5), (_drafts.Get("original").Published, _drafts.Get("original").NextVersion));
        Assert.Equal(5, await new DraftTrial(_folders, _host, _state).PublishAsync("original", CancellationToken.None));

        // Deleted and started again under the same id as a new course: nothing is remembered of the old one.
        _drafts.Delete("original");
        Directory.Delete(Path.Combine(_root, "school", "original"), recursive: true);
        _creator.Start(new StartDraftRequest(Id: "original"));
        Assert.Null(_drafts.Get("original").Published);
    }

    [Fact]
    public void A_file_of_a_course_is_listed_read_written_and_deleted()
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));

        Assert.Equal(["course.json", "entries.json", "exercises/straight-and-level.json", "lessons/before-you-fly.json", "lessons/straight-and-level.json", "manifest.json"], _files.All("mine").Select(f => f.Path));
        Assert.Equal("lessons/*.json", _files.All("mine").Single(f => f.Path == "lessons/before-you-fly.json").Kind);

        var lesson = _files.Read("mine", "lessons/before-you-fly.json");
        _files.Write("mine", "lessons/before-you-fly.json", lesson.Text.Replace("Before you fly", "Before the first flight", StringComparison.Ordinal));
        Assert.Contains("Before the first flight", _files.Read("mine", "lessons/before-you-fly.json").Text, StringComparison.Ordinal);
        Assert.Null(_drafts.Get("mine").Problem);

        // A new file is written by its path; a lesson no section names is the reader's to refuse, not the save's.
        _files.Write("mine", "lessons/second.json", lesson.Text.Replace("\"before-you-fly\"", "\"second\"", StringComparison.Ordinal));
        Assert.Contains("second", _drafts.Get("mine").Problem, StringComparison.Ordinal);
        _files.Delete("mine", "lessons/second.json");
        Assert.Null(_drafts.Get("mine").Problem);
        Assert.Equal(404, Assert.Throws<AuthoringException>(() => _files.Read("mine", "lessons/second.json")).StatusCode);
    }

    [Fact]
    public void Recordings_are_looked_for_in_the_course_and_in_the_one_it_was_copied_from_and_only_a_readable_course_grades()
    {
        _host.Install("original", version: 1);
        _creator.Start(new StartDraftRequest(From: "original", Id: "mine"));
        var regrade = new DraftRegrade(_folders, _host);
        _host.Abilities = new HostAbilities(true, false, RegradeRecordings: true);

        regrade.Recordings("mine", "straight-and-level");
        Assert.Equal(["mine", "original"], _host.Asked!.Value.Courses);
        Assert.Equal("straight-and-level", _host.Asked.Value.Exercise);

        Assert.Equal(404, Assert.Throws<AuthoringException>(() => regrade.Regrade("mine", "nothing", "r1")).StatusCode);
        Assert.Equal(404, Assert.Throws<AuthoringException>(() => regrade.Regrade("mine", "straight-and-level", "r1")).StatusCode);
        File.Delete(Path.Combine(_folders.Existing("mine"), "course.json"));
        Assert.Contains("course.json", Assert.Throws<AuthoringException>(() => regrade.Regrade("mine", "straight-and-level", "r1")).Message, StringComparison.Ordinal);

        // A host without recordings is never asked.
        _host.Abilities = new HostAbilities(true, false, false);
        Assert.Equal(409, Assert.Throws<AuthoringException>(() => regrade.Recordings("mine", "straight-and-level")).StatusCode);
    }

    [Fact]
    public void Every_change_to_a_file_is_undone_and_done_again_in_order()
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));
        var original = _files.Read("mine", "manifest.json").Text;
        Assert.Null(_drafts.Get("mine").Undo);

        _files.Write("mine", "manifest.json", original.Replace("New course", "First", StringComparison.Ordinal));
        _files.Write("mine", "manifest.json", original.Replace("New course", "Second", StringComparison.Ordinal));
        _files.Write("mine", "variables.json", "[]");
        _files.Delete("mine", "entries.json");
        // A save that changes nothing is no step.
        _files.Write("mine", "variables.json", "[]");
        Assert.Equal(("entries.json", null), (_drafts.Get("mine").Undo, _drafts.Get("mine").Redo));

        // Back, one file at a time, across files: a deleted file returns, a new one goes.
        Assert.Equal("entries.json", _files.Undo("mine"));
        Assert.True(File.Exists(Path.Combine(_folders.Existing("mine"), "entries.json")));
        Assert.Equal("variables.json", _files.Undo("mine"));
        Assert.False(File.Exists(Path.Combine(_folders.Existing("mine"), "variables.json")));
        Assert.Equal("manifest.json", _files.Undo("mine"));
        Assert.Contains("First", _files.Read("mine", "manifest.json").Text, StringComparison.Ordinal);
        Assert.Equal("manifest.json", _files.Undo("mine"));
        Assert.Equal(original, _files.Read("mine", "manifest.json").Text);
        Assert.Null(_files.Undo("mine"));

        Assert.Equal("manifest.json", _files.Redo("mine"));
        Assert.Equal("manifest.json", _files.Redo("mine"));
        Assert.Contains("Second", _files.Read("mine", "manifest.json").Text, StringComparison.Ordinal);
        Assert.Equal(("manifest.json", "variables.json"), (_drafts.Get("mine").Undo, _drafts.Get("mine").Redo));

        // A new change after an undo lets go of what was undone.
        _files.Write("mine", "manifest.json", original.Replace("New course", "Third", StringComparison.Ordinal));
        Assert.Null(_drafts.Get("mine").Redo);
        Assert.Null(_files.Redo("mine"));
        Assert.Equal("manifest.json", _files.Undo("mine"));
        Assert.Contains("Second", _files.Read("mine", "manifest.json").Text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_history_keeps_the_last_hundred_changes_and_goes_with_the_course()
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));
        for (var step = 1; step <= DraftHistory.Steps + 20; step++) _files.Write("mine", "variables.json", $"[{step}]");

        var kept = Path.Combine(_root, "drafts", ".state", "mine.history");
        Assert.Equal(DraftHistory.Steps, Directory.GetFiles(kept, "*.json").Length);
        var undone = 0;
        while (_files.Undo("mine") is not null) undone++;
        Assert.Equal(DraftHistory.Steps, undone);
        Assert.Equal("[20]\n", _files.Read("mine", "variables.json").Text);

        _drafts.Delete("mine");
        Assert.False(Directory.Exists(kept));
        _creator.Start(new StartDraftRequest(Id: "mine"));
        Assert.Null(_drafts.Get("mine").Undo);
    }

    [Theory]
    [InlineData("../manifest.json")]
    [InlineData("lessons/../manifest.json")]
    [InlineData("lessons/..json")]
    [InlineData("lessons/Shouting.json")]
    [InlineData("lessons/deeper/x.json")]
    [InlineData("images/x.json")]
    [InlineData("notes.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("voice/x.mp3")]
    [InlineData("lessons/..\\..\\..\\x.json")]
    [InlineData("lessons\\x.json")]
    public void Only_a_file_a_course_holds_is_written(string path)
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));
        var before = Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Length;

        Assert.Equal(400, Assert.Throws<AuthoringException>(() => _files.Write("mine", path, "{}")).StatusCode);
        Assert.Equal(400, Assert.Throws<AuthoringException>(() => _files.Read("mine", path)).StatusCode);
        Assert.Equal(before, Directory.GetFiles(_root, "*", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public void What_is_not_json_is_not_saved_and_the_two_files_every_course_has_are_not_deleted()
    {
        _creator.Start(new StartDraftRequest(Id: "mine"));
        var before = _files.Read("mine", "course.json").Text;

        var refused = Assert.Throws<AuthoringException>(() => _files.Write("mine", "course.json", "{ \"stages\": [ }"));
        Assert.Contains("not JSON", refused.Message, StringComparison.Ordinal);
        Assert.Equal(before, _files.Read("mine", "course.json").Text);
        Assert.Equal(400, Assert.Throws<AuthoringException>(() => _files.Write("mine", "course.json", new string(' ', DraftFiles.LargestBytes) + "{}")).StatusCode);
        Assert.Equal(400, Assert.Throws<AuthoringException>(() => _files.Delete("mine", "manifest.json")).StatusCode);
        Assert.Equal(400, Assert.Throws<AuthoringException>(() => _files.Delete("mine", "course.json")).StatusCode);
        Assert.Equal(404, Assert.Throws<AuthoringException>(() => _files.Delete("mine", "variables.json")).StatusCode);
    }

    private sealed record Place(string Folder) : IDraftPlace;

    /// <summary>A host with a folder of courses, each the template under another id.</summary>
    private sealed class FakeHost(string folder) : IAuthoringHost
    {
        public HostAbilities Abilities { get; set; } = new(true, false, false);

        public List<string> Tried { get; } = [];

        public List<string> Published { get; } = [];

        public bool Refuse { get; set; }

        public IReadOnlyList<HostCourse> Courses() => Directory.Exists(folder)
            ? [.. Directory.GetDirectories(folder).Select(course => new CoursePackage(course)).Select(c => new HostCourse(c.Id, c.Manifest.Title, c.Manifest.Version, c.Folder))]
            : [];

        public string Install(string id, int version)
        {
            var course = Path.Combine(folder, id);
            CourseTemplate.WriteTo(course);
            ManifestFile.In(course)!.Set("id", id).Set("version", version).Set("title", char.ToUpperInvariant(id[0]) + id[1..]).Set("unfinished", null).Set("author", "Somebody").Save();
            return course;
        }

        public Task TryAsync(string draft, CancellationToken ct)
        {
            Tried.Add(draft);
            return Task.CompletedTask;
        }

        /// <summary>The course ids and the exercise the recordings were last asked for.</summary>
        public (IReadOnlyCollection<string> Courses, string Exercise)? Asked { get; private set; }

        public IReadOnlyList<HostRecording> Recordings(IReadOnlyCollection<string> courseIds, string exerciseId)
        {
            Asked = (courseIds, exerciseId);
            return [];
        }

        public RecordingGrades? Grade(string recordingId, PositiveRate.Grader.ExerciseSpec exercise) => null;

        public IReadOnlyDictionary<string, double>? Readings() => null;

        public Task PublishAsync(string draft, CancellationToken ct)
        {
            if (Refuse) throw new InvalidOperationException("The host refuses.");

            Published.Add(draft);
            return Task.CompletedTask;
        }
    }
}
