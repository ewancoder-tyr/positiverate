using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PositiveRate.Grader;
using Xunit;

namespace PositiveRate.Server.Tests;

public sealed class CoursesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-courses-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private string Folder(string name, string manifest)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
        File.WriteAllText(Path.Combine(folder, "manifest.json"), manifest);
        return folder;
    }

    private const string Manifest = """{"id": "tiny", "format": 1, "version": 1, "title": "Tiny", "summary": "One lesson.", "author": "A test", "aircraft": "C172"}""";

    [Fact]
    public void The_schools_own_course_is_read_from_its_folder()
    {
        var library = new CourseLibrary(TestSchool.CoursesDir);

        Assert.Empty(library.Refused);
        // Our three courses and nothing else: what a checkout's school teaches.
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], library.Courses.Select(c => c.Id).Order(StringComparer.Ordinal));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Directory.GetFileSystemEntries(TestSchool.CoursesDir).Select(Path.GetFileName).Where(name => name != RemovedCourses.Folder).Order(StringComparer.Ordinal));
        var course = library.Require(TestSchool.CourseId);
        Assert.Equal("C172", course.Manifest.Aircraft);
        Assert.NotNull(library.Require(TestSchool.CourseId).Find("straight-level"));
        Assert.Throws<NotFoundException>(() => library.Require("no-such-course"));
    }

    [Fact]
    public void A_course_that_is_wrong_is_refused_by_name_and_the_school_runs_without_it()
    {
        Folder("tiny", Manifest);
        Folder("renamed", Manifest);
        Folder("Shouting", Manifest.Replace("tiny", "Shouting", StringComparison.Ordinal));
        Folder("unreadable", "{ not json");

        var library = new CourseLibrary(_root);

        Assert.Empty(library.Courses);
        Assert.Equal(["Shouting", "renamed", "tiny", "unreadable"], library.Refused.Select(r => r.Folder));
        Assert.Contains("course.json is missing", library.Refused.Single(r => r.Folder == "tiny").Problem, StringComparison.Ordinal);
        Assert.Contains("name of the course's folder", library.Refused.Single(r => r.Folder == "renamed").Problem, StringComparison.Ordinal);
        Assert.Contains("lower-case", library.Refused.Single(r => r.Folder == "Shouting").Problem, StringComparison.Ordinal);
        Assert.Contains("manifest.json", library.Refused.Single(r => r.Folder == "unreadable").Problem, StringComparison.Ordinal);
        // The engine's own lines are spoken whatever is installed.
        Assert.True(library.IsPrompt(FuelWatch.Prompt));
    }

    [Fact]
    public async Task A_school_with_no_course_still_starts_and_says_what_it_refused()
    {
        Folder("tiny", Manifest);
        await using var school = await TestSchool.StartAsync(_root);

        var courses = await school.Http.GetFromJsonAsync<JsonElement>("/api/courses");
        Assert.False(courses.TryGetProperty("active", out _));
        Assert.Empty(courses.GetProperty("courses").EnumerateArray());
        Assert.Equal("tiny", Assert.Single(courses.GetProperty("refused").EnumerateArray()).GetProperty("folder").GetString());
        Assert.False((await school.Http.GetFromJsonAsync<JsonElement>("/api/student")).TryGetProperty("course", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync("/api/courses/tiny/syllabus")).StatusCode);
    }

    [Fact]
    public async Task The_courses_are_listed_with_the_students_progress_and_the_one_they_are_taking()
    {
        await using var school = await TestSchool.StartAsync();
        var own = $"/api/courses/{TestSchool.CourseId}";

        var before = await school.Http.GetFromJsonAsync<JsonElement>("/api/courses");
        Assert.Equal(TestSchool.CourseId, before.GetProperty("active").GetString());
        var listed = before.GetProperty("courses").EnumerateArray().Single(c => c.GetProperty("manifest").GetProperty("id").GetString() == TestSchool.CourseId);
        Assert.Equal("C172 PPL: First Solo", listed.GetProperty("manifest").GetProperty("title").GetString());
        Assert.Equal(TestSchool.Course.Curriculum.Lessons.Count, listed.GetProperty("lessons").GetInt32());
        Assert.Equal(7, listed.GetProperty("stages").GetInt32());
        Assert.Equal(0, listed.GetProperty("done").GetInt32());

        Assert.True((await school.Http.PutAsJsonAsync($"{own}/lessons/straight-level", new { done = true })).IsSuccessStatusCode);
        // A practice lesson is beside the course, so it is not counted in it.
        Assert.True((await school.Http.PutAsJsonAsync($"{own}/lessons/braking", new { done = true })).IsSuccessStatusCode);
        Assert.Equal(1, (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("courses")[0].GetProperty("done").GetInt32());

        // The same lesson id in another course is another lesson: Extreme conditions has none by that name, and its own progress is its own.
        var extreme = $"/api/courses/{TestSchool.ExtremeCourseId}";
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PutAsJsonAsync($"{extreme}/lessons/straight-level", new { done = true })).StatusCode);
        Assert.True((await school.Http.PutAsJsonAsync($"{extreme}/lessons/short-field", new { done = true })).IsSuccessStatusCode);
        var both = (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("courses").EnumerateArray().ToDictionary(c => c.GetProperty("manifest").GetProperty("id").GetString()!, c => c.GetProperty("done").GetInt32());
        Assert.Equal(1, both[TestSchool.CourseId]);
        Assert.Equal(1, both[TestSchool.ExtremeCourseId]);

        var syllabus = await school.Http.GetFromJsonAsync<JsonElement>($"{own}/syllabus");
        Assert.Equal(TestSchool.CourseId, syllabus.GetProperty("manifest").GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync("/api/courses/no-such-course/syllabus")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PutAsJsonAsync("/api/courses/no-such-course/lessons/straight-level", new { done = true })).StatusCode);
    }

    [Fact]
    public async Task A_course_is_completed_when_every_lesson_is_done_and_then_says_when_and_its_mastery()
    {
        var copy = TestCourses.Copy(new CoursePackage(TestCourses.ThreeLines), _root);
        var id = Path.GetFileName(copy);
        await using var school = await TestSchool.StartAsync(_root);
        async Task<JsonElement> Listed() => (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("courses")[0];

        Assert.True((await school.Http.PutAsJsonAsync($"/api/courses/{id}/lessons/mock-level-30", new { done = true, at = "2026-11-20T09:00:00Z" })).IsSuccessStatusCode);
        var started = await Listed();
        Assert.False(started.TryGetProperty("completedAt", out _));
        Assert.False(started.TryGetProperty("mastery", out _));

        Assert.True((await school.Http.PutAsJsonAsync($"/api/courses/{id}/lessons/mock-level-10", new { done = true, at = "2026-11-27T10:00:00Z" })).IsSuccessStatusCode);
        var completed = await Listed();
        // The day of the last lesson done, whatever the order they were done in.
        Assert.Equal(new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero), completed.GetProperty("completedAt").GetDateTimeOffset());
        // Both lessons are flown, and were ticked by hand without a pass: the weakest stands at zero.
        Assert.Equal(0, completed.GetProperty("mastery").GetProperty("level").GetInt32());
        Assert.False(completed.GetProperty("mastery").GetProperty("captain").GetBoolean());
    }

    [Fact]
    public async Task The_name_for_a_certificate_is_kept_trimmed_and_a_blank_one_is_none()
    {
        await using var school = await TestSchool.StartAsync();

        var named = await school.Http.PutAsJsonAsync("/api/student/preferences", new { pilotName = "  Sam Pilot " });
        Assert.Equal("Sam Pilot", (await named.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("preferences").GetProperty("pilotName").GetString());
        var blank = await school.Http.PutAsJsonAsync("/api/student/preferences", new { pilotName = "   " });
        Assert.False((await blank.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("preferences").TryGetProperty("pilotName", out _));
        Assert.Equal(HttpStatusCode.BadRequest, (await school.Http.PutAsJsonAsync("/api/student/preferences", new { pilotName = new string('a', 61) })).StatusCode);
    }

    /// <summary>An unfinished course stays installed and readable, but is in no list and can't be chosen, unless the constructor put it there as a trial.</summary>
    [Fact]
    public async Task An_unfinished_course_is_hidden_unless_it_is_a_trial()
    {
        await using var school = await TestSchool.StartAsync(extraDir: TestSchool.DraftsDir);
        async Task<List<string?>> Listed() =>
            [.. (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("courses").EnumerateArray().Select(c => c.GetProperty("manifest").GetProperty("id").GetString())];

        Assert.True(TestSchool.Advanced.Manifest.Unfinished);
        Assert.DoesNotContain(TestSchool.AdvancedCourseId, await Listed());
        Assert.Equal(HttpStatusCode.BadRequest, (await school.Http.PutAsJsonAsync("/api/student/preferences", new { activeCourse = TestSchool.AdvancedCourseId })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await school.Http.GetAsync($"/api/courses/{TestSchool.AdvancedCourseId}/syllabus")).StatusCode);

        Directory.CreateDirectory(Path.Combine(school.DataDir, "trials"));
        await File.WriteAllTextAsync(Path.Combine(school.DataDir, "trials", TestSchool.AdvancedCourseId + ".txt"), "fingerprint");

        Assert.Contains(TestSchool.AdvancedCourseId, await Listed());
        Assert.True((await school.Http.PutAsJsonAsync("/api/student/preferences", new { activeCourse = TestSchool.AdvancedCourseId })).IsSuccessStatusCode);
    }

    [Fact]
    public async Task Only_an_installed_course_can_be_chosen_and_not_while_recording()
    {
        await using var school = await TestSchool.StartAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await school.Http.PutAsJsonAsync("/api/student/preferences", new { activeCourse = "no-such-course" })).StatusCode);
        var other = await school.Http.PutAsJsonAsync("/api/student/preferences", new { activeCourse = TestSchool.ExtremeCourseId });
        Assert.Equal(TestSchool.ExtremeCourseId, (await other.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("course").GetString());
        var chosen = await school.Http.PutAsJsonAsync("/api/student/preferences", new { activeCourse = TestSchool.CourseId });
        Assert.Equal(TestSchool.CourseId, (await chosen.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("course").GetString());

        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(0, 2));
        await school.StartAsync("straight-level");
        Assert.Equal(TestSchool.CourseId, (await school.LiveAsync()).GetProperty("attempt").GetProperty("courseId").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.PutAsJsonAsync("/api/student/preferences", new { })).StatusCode);
        // Saving the other preferences leaves the course alone, so it is never refused.
        Assert.True((await school.Http.PutAsJsonAsync("/api/student/preferences", new { activeCourse = TestSchool.CourseId, autoEnd = true })).IsSuccessStatusCode);
    }

    [Fact]
    public async Task The_engine_describes_everything_our_course_is_made_of()
    {
        await using var school = await TestSchool.StartAsync();
        var engine = await school.Http.GetFromJsonAsync<JsonElement>("/api/engine");
        var names = (string list) => engine.GetProperty(list).EnumerateArray().Select(k => k.GetProperty("name").GetString()!).ToHashSet();

        // Every kind our exercises use is described, with what can be set on it.
        var syllabus = await school.Http.GetStringAsync($"/api/courses/{TestSchool.CourseId}/syllabus");
        var (checks, conditions, fields) = (names("checks"), names("conditions"), names("fields"));
        using var read = JsonDocument.Parse(syllabus);
        foreach (var task in read.RootElement.GetProperty("exercises").EnumerateArray().SelectMany(e => e.GetProperty("tasks").EnumerateArray()))
        {
            foreach (var check in task.GetProperty("checks").EnumerateArray()) Assert.Contains(check.GetProperty("type").GetString()!, checks);
            if (!task.GetProperty("pattern").TryGetProperty("steps", out var steps)) continue;
            foreach (var condition in steps.EnumerateArray().SelectMany(s => s.GetProperty("conditions").EnumerateArray()))
            {
                Assert.Contains(condition.GetProperty("op").GetString()!, conditions);
                Assert.Contains(condition.GetProperty("field").GetString()!, fields);
            }
        }

        var deviation = engine.GetProperty("checks").EnumerateArray().Single(k => k.GetProperty("name").GetString() == "deviation");
        Assert.False(string.IsNullOrWhiteSpace(deviation.GetProperty("summary").GetString()));
        Assert.Contains(deviation.GetProperty("parameters").EnumerateArray(), p => p.GetProperty("name").GetString() == "field" && p.GetProperty("type").GetString() == "field");
        var airspeed = engine.GetProperty("fields").EnumerateArray().Single(f => f.GetProperty("name").GetString() == "airspeedKt");
        Assert.Equal("Airspeed", airspeed.GetProperty("label").GetString());
        Assert.Contains("engine", engine.GetProperty("systems").EnumerateArray().Select(s => s.GetString()));
        Assert.Equal(["altitude", "speed", "attitude", "heading", "smoothness", "duration"], engine.GetProperty("strictnessCategories").EnumerateArray().Select(c => c.GetString()));
        Assert.Equal([1, 0.9, 0.8, 0.7, 0.5], engine.GetProperty("levelFactors").EnumerateArray().Select(f => f.GetDouble()));
        Assert.Equal(ExerciseGrader.Version, engine.GetProperty("graderVersion").GetString());
    }

    [Fact]
    public void The_fuel_reserve_is_the_courses_and_is_warned_of_once_until_topped_up()
    {
        static PositiveRate.Protocol.TelemetrySample Fuel(double kg) => new() { SimTimeS = 0, WallTimeMs = 0, FuelLeftKg = kg / 2, FuelRightKg = kg / 2 };
        var watch = new FuelWatch();

        // No course has said what the reserve is: nothing is watched.
        Assert.False(watch.IsDue(Fuel(1)));

        watch.Watch(TestSchool.Course.Manifest.LowFuelKg);
        Assert.Equal(14, TestSchool.Course.Manifest.LowFuelKg);
        Assert.False(watch.IsDue(Fuel(20)));
        Assert.True(watch.IsDue(Fuel(13.9)));
        Assert.False(watch.IsDue(Fuel(13)));
        Assert.False(watch.IsDue(Fuel(15)));
        Assert.False(watch.IsDue(Fuel(17)));
        Assert.True(watch.IsDue(Fuel(13)));
    }

    [Fact]
    public async Task A_courses_picture_is_served_as_a_picture_and_nothing_else_of_the_course_is()
    {
        await using var school = await TestSchool.StartAsync();
        var own = $"/api/courses/{TestSchool.CourseId}";

        var picture = await school.Http.GetAsync($"{own}/images/pattern.svg");
        Assert.Equal("image/svg+xml", picture.Content.Headers.ContentType?.MediaType);
        Assert.Contains("sandbox", picture.Headers.GetValues("Content-Security-Policy").Single(), StringComparison.Ordinal);
        Assert.Equal("nosniff", picture.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"{own}/images/..%2Fmanifest.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"{own}/images/manifest.json")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"{own}/images/nothing.png")).StatusCode);

        // Our own course: its pages come with it, with the variables put in. Another course has its own, and one without pages serves none.
        var syllabus = await school.Http.GetFromJsonAsync<JsonElement>($"{own}/syllabus");
        Assert.Equal(2, syllabus.GetProperty("checklists").GetProperty("checklists").GetArrayLength());
        var steam = syllabus.GetProperty("checklists").GetProperty("checklists")[0].GetProperty("groups").EnumerateArray().SelectMany(g => g.GetProperty("lists").EnumerateArray())
            .SelectMany(l => l.GetProperty("items").EnumerateArray()).Where(i => i.TryGetProperty("variants", out _)).Select(i => i.GetProperty("variants").GetProperty("steam").ValueKind).ToList();
        // A line the steam panel lacks reaches the page as null, not left out: left out, the line would read as on the G1000.
        Assert.Contains(JsonValueKind.Null, steam);
        Assert.Contains(JsonValueKind.Object, steam);
        var figures = syllabus.GetProperty("reference").GetProperty("blocks").EnumerateArray().Single(b => b.GetProperty("type").GetString() == "figures").GetProperty("figures");
        Assert.Equal("75 kts", figures.EnumerateArray().Single(f => f.GetProperty("id").GetString() == "vy").GetProperty("value").GetString());
        Assert.True(syllabus.GetProperty("theory").GetArrayLength() > 20);
        var extreme = await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{TestSchool.ExtremeCourseId}/syllabus");
        Assert.Equal(TestSchool.Extreme.Theory.Select(t => t.Id), extreme.GetProperty("theory").EnumerateArray().Select(t => t.GetProperty("id").GetString()));
        Assert.NotEqual(syllabus.GetProperty("theory").GetArrayLength(), extreme.GetProperty("theory").GetArrayLength());

        var tiny = Folder("tiny", Manifest);
        File.WriteAllText(Path.Combine(tiny, "course.json"), """{"stages": [{"number": 1, "title": "Only", "summary": "", "sections": [{"id": "s", "title": "S", "summary": "", "lessons": ["read"]}]}]}""");
        Directory.CreateDirectory(Path.Combine(tiny, "lessons"));
        File.WriteAllText(Path.Combine(tiny, "lessons", "read.json"), """{"id": "read", "kind": "ground", "title": "Read", "tagline": "", "briefing": "", "sections": [{"steps": ["Read."]}]}""");
        await using var small = await TestSchool.StartAsync(_root);
        var bare = await small.Http.GetFromJsonAsync<JsonElement>("/api/courses/tiny/syllabus");
        Assert.False(bare.TryGetProperty("checklists", out _));
        Assert.False(bare.TryGetProperty("reference", out _));
        Assert.False(bare.TryGetProperty("theory", out _));
    }

    [Fact]
    public async Task A_course_brings_the_audio_of_its_own_lines_and_only_its_lines_are_spoken()
    {
        // Extreme conditions, copied without the audio it carries in the checkout, with a voice that says one of its lines.
        var line = TestSchool.Extreme.Prompts.Order(StringComparer.Ordinal).First();
        var course = TestCourses.Copy(TestSchool.Extreme, _root);
        Directory.CreateDirectory(Path.Combine(course, "voice", "us"));
        File.WriteAllText(Path.Combine(course, "voice", "us", LineAudio.FileName(line) + ".mp3"), "spoken");
        await using var school = await TestSchool.StartAsync(_root);

        var audio = await school.Http.GetAsync($"/api/speech?text={Uri.EscapeDataString(line)}&course={TestSchool.ExtremeCourseId}&voice=us");
        Assert.Equal("audio/mpeg", audio.Content.Headers.ContentType?.MediaType);
        Assert.Equal("spoken", await audio.Content.ReadAsStringAsync());
        // A line no course says is never spoken, whatever audio lies in a course's folder.
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync("/api/speech?text=Anything")).StatusCode);
    }
}
