using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PositiveRate.Authoring;
using PositiveRate.Grader;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>The constructor mounted in a school: its courses to start from are the school's, and a course tried is a course installed.</summary>
public sealed class AuthoringTests : IDisposable
{
    private readonly string _courses = TestSchool.CopyOfCourses(Path.Combine(Path.GetTempPath(), "positiverate-authoring-courses-" + Guid.NewGuid().ToString("N")));

    public void Dispose() => Directory.Delete(_courses, recursive: true);

    [Fact]
    public async Task A_copy_of_an_installed_course_is_tried_in_the_school_and_tried_again_after_a_change()
    {
        await using var school = await TestSchool.StartAsync(_courses);
        var state = await school.Http.GetFromJsonAsync<AuthoringState>("/api/authoring", JsonSerializerOptions.Web);
        Assert.Equal(new HostAbilities(true, true, true), state!.Abilities);
        Assert.Empty(state.Drafts);
        Assert.Contains(state.Courses, c => c.Id == TestSchool.ExtremeCourseId && c.Title == "C172 PPL: Extreme conditions");

        var started = await school.Http.PostAsJsonAsync("/api/authoring/drafts", new StartDraftRequest(TestSchool.ExtremeCourseId, "my-extreme", "My extreme"));
        Assert.Equal("my-extreme", (await started.Content.ReadFromJsonAsync<StartedDraft>(JsonSerializerOptions.Web))!.Id);
        var draft = await school.Http.GetFromJsonAsync<DraftDetail>("/api/authoring/drafts/my-extreme", JsonSerializerOptions.Web);
        Assert.Null(draft!.Problem);
        Assert.Null(draft.InSchool);
        Assert.Equal(TestSchool.ExtremeCourseId, draft.ClonedFrom!.Id);
        // Nothing is in the school yet: the copy lies in the school's data, not among its courses.
        Assert.False(Directory.Exists(Path.Combine(_courses, "my-extreme")));
        Assert.DoesNotContain("my-extreme", await CourseIdsAsync(school));

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/authoring/drafts/my-extreme/try", null)).StatusCode);
        Assert.Contains("my-extreme", await CourseIdsAsync(school));
        var tried = await school.Http.GetFromJsonAsync<DraftDetail>("/api/authoring/drafts/my-extreme", JsonSerializerOptions.Web);
        Assert.Equal((1, true), (tried!.InSchool, tried.InSchoolTrial));
        // A copy is its maker's: the school shows it without the author of the course it was copied from.
        Assert.DoesNotContain("Positive Rate", File.ReadAllText(Path.Combine(_courses, "my-extreme", "manifest.json")), StringComparison.Ordinal);
        Assert.Contains(TestSchool.ExtremeCourseId, await CourseIdsAsync(school));

        // Changed and tried again: the school now teaches the change, and the copy it had is kept aside.
        var manifest = Path.Combine(school.DataDir, "drafts", "my-extreme", "manifest.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"version\": 1", "\"version\": 2", StringComparison.Ordinal));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/authoring/drafts/my-extreme/try", null)).StatusCode);
        Assert.Equal(2, (await school.Http.GetFromJsonAsync<DraftDetail>("/api/authoring/drafts/my-extreme", JsonSerializerOptions.Web))!.InSchool);
        // The school's copy was this school's own trial, untouched: it is let go, not kept aside.
        Assert.False(Directory.Exists(Path.Combine(_courses, ".removed")));

        // Changed through the constructor, published, and tried again: the published copy is one that could be lost, so it is kept.
        var file = await school.Http.GetFromJsonAsync<DraftFileText>("/api/authoring/drafts/my-extreme/file?path=manifest.json", JsonSerializerOptions.Web);
        var saved = await school.Http.PutAsJsonAsync("/api/authoring/drafts/my-extreme/file?path=manifest.json", new SaveFileRequest(file!.Text.Replace("My extreme", "My own extreme", StringComparison.Ordinal)));
        Assert.Equal("My own extreme", (await saved.Content.ReadFromJsonAsync<DraftDetail>(JsonSerializerOptions.Web))!.Title);
        var published = await school.Http.PostAsync("/api/authoring/drafts/my-extreme/publish", null);
        Assert.Equal(2, (await published.Content.ReadFromJsonAsync<PublishedDraft>(JsonSerializerOptions.Web))!.Version);
        Assert.False((await school.Http.GetFromJsonAsync<DraftDetail>("/api/authoring/drafts/my-extreme", JsonSerializerOptions.Web))!.InSchoolTrial);
        Assert.False(Directory.Exists(Path.Combine(_courses, ".removed")));
        Assert.Contains("My own extreme", File.ReadAllText(Path.Combine(_courses, "my-extreme", "manifest.json")), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/authoring/drafts/my-extreme/try", null)).StatusCode);
        Assert.Single(Directory.GetDirectories(Path.Combine(_courses, ".removed")));
        // And a trial copy that somebody changed in the school, by adding a file to it, is kept as well.
        File.WriteAllText(Path.Combine(_courses, "my-extreme", "images", "added.png"), "x");
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/authoring/drafts/my-extreme/try", null)).StatusCode);
        Assert.Equal(2, Directory.GetDirectories(Path.Combine(_courses, ".removed")).Length);
        Assert.Equal(10, (await school.Http.GetFromJsonAsync<List<DraftFile>>("/api/authoring/drafts/my-extreme/files", JsonSerializerOptions.Web))!.Count(f => f.Kind is "lessons/*.json" or "exercises/*.json" or "exams/*.json"));

        var archive = await school.Http.GetAsync("/api/authoring/drafts/my-extreme/archive");
        Assert.Equal("application/zip", archive.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync("/api/authoring/drafts/my-extreme")).StatusCode);
        Assert.Contains("my-extreme", await CourseIdsAsync(school));
    }

    [Fact]
    public async Task What_the_constructor_refuses_is_said_as_every_error_of_the_school_is()
    {
        await using var school = await TestSchool.StartAsync(_courses);

        var taken = await school.Http.PostAsJsonAsync("/api/authoring/drafts", new StartDraftRequest(Id: TestSchool.CourseId));
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Contains("taken", (await taken.Content.ReadFromJsonAsync<ErrorResponse>(JsonSerializerOptions.Web))!.Error, StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync("/api/authoring/drafts/nothing")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PostAsync("/api/authoring/drafts/nothing/try", null)).StatusCode);

        // A course that a school would refuse is not tried, and the reader's reason is given.
        await school.Http.PostAsJsonAsync("/api/authoring/drafts", new StartDraftRequest(Id: "mine"));
        File.Delete(Path.Combine(school.DataDir, "drafts", "mine", "course.json"));
        var refused = await school.Http.PostAsync("/api/authoring/drafts/mine/try", null);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("course.json", (await refused.Content.ReadFromJsonAsync<ErrorResponse>(JsonSerializerOptions.Web))!.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("mine", await CourseIdsAsync(school));
    }

    [Fact]
    public async Task A_recording_is_graded_again_with_the_course_being_worked_on_and_keeps_the_grade_it_has()
    {
        await using var school = await TestSchool.StartAsync(_courses);
        const string draft = "/api/authoring/drafts/mine";
        await school.Http.PostAsJsonAsync("/api/authoring/drafts", new StartDraftRequest(Id: "mine"));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"{draft}/try", null)).StatusCode);

        // Nothing is connected: there is nothing to read, and that is an answer.
        Assert.Null((await school.Http.GetFromJsonAsync<SimReadings>("/api/authoring/readings", JsonSerializerOptions.Web))!.Values);

        // The template's level flight, flown in the school: the opening, then thirty seconds.
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(0, 2));
        var started = await school.Http.PostAsJsonAsync("/api/courses/mine/exercises/straight-and-level/attempts", new { });
        started.EnsureSuccessStatusCode();
        var recording = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        await school.FlyAsync(socket, TestSchool.LevelFlight(2, 60));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{recording}/finish", null)).StatusCode);

        // The sim is connected now: what it reads can be taken as a target.
        var readings = (await school.Http.GetFromJsonAsync<SimReadings>("/api/authoring/readings", JsonSerializerOptions.Web))!.Values!;
        Assert.Equal((105, 3000), (readings["airspeedKt"], readings["altitudeFtMsl"]));

        var offered = await school.Http.GetFromJsonAsync<List<HostRecording>>($"{draft}/recordings?exercise=straight-and-level", JsonSerializerOptions.Web);
        var flown = Assert.Single(offered!);
        Assert.Equal((recording, "mine", true), (flown.Id, flown.CourseId, flown.Passed));

        // Unchanged, the course grades the flight as it was graded.
        var same = await RegradeAsync(school, draft, recording);
        Assert.Equal((same.ScoreBefore, same.PassedBefore), (same.ScoreNow, (bool?)same.PassedNow));
        Assert.All(same.Checks, check => Assert.Equal((check.StatusBefore, check.ActualBefore), ((CheckStatus?)check.StatusNow, check.ActualNow)));

        // With a limit the flight did not meet (airspeed at least 110, flown at 105), the same flight fails, and says where.
        var file = await school.Http.GetFromJsonAsync<DraftFileText>($"{draft}/file?path=exercises/straight-and-level.json", JsonSerializerOptions.Web);
        var changed = file!.Text.Replace("\"checks\": [", "\"checks\": [ { \"id\": \"fast\", \"type\": \"range\", \"label\": \"Fast enough\", \"field\": \"airspeedKt\", \"min\": 110, \"unit\": \" kts\", \"scope\": \"hold\" },", StringComparison.Ordinal);
        Assert.NotEqual(file.Text, changed);
        (await school.Http.PutAsJsonAsync($"{draft}/file?path=exercises/straight-and-level.json", new SaveFileRequest(changed))).EnsureSuccessStatusCode();
        var stricter = await RegradeAsync(school, draft, recording);
        Assert.True(stricter.PassedBefore);
        Assert.False(stricter.PassedNow);
        var added = stricter.Checks.Single(c => c.CheckId == "fast");
        Assert.Equal((null, CheckStatus.Fail), (added.StatusBefore, added.StatusNow));
        Assert.Contains("105", added.ActualNow, StringComparison.Ordinal);

        // The recording itself is as it was: nothing was stored, and the school still teaches what was tried.
        var kept = await school.Http.GetFromJsonAsync<JsonElement>($"/api/attempts/{recording}");
        Assert.True(kept.GetProperty("grade").GetProperty("passed").GetBoolean());
        Assert.DoesNotContain(kept.GetProperty("grade").GetProperty("tasks").EnumerateArray().SelectMany(t => t.GetProperty("checks").EnumerateArray()), c => c.GetProperty("id").GetString() == "fast");

        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PostAsync($"{draft}/regrade?exercise=straight-and-level&recording=nothing", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PostAsync($"{draft}/regrade?exercise=nothing&recording={recording}", null)).StatusCode);
    }

    private static async Task<Regraded> RegradeAsync(TestSchool school, string draft, string recording)
    {
        var response = await school.Http.PostAsync($"{draft}/regrade?exercise=straight-and-level&recording={recording}", null);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Regraded>(JsonSerializerOptions.Web))!;
    }

    /// <summary>Everything the constructor's web library sends or receives.</summary>
    private static readonly Type[] Roots = [typeof(AuthoringState), typeof(StartDraftRequest), typeof(StartedDraft), typeof(DraftDetail), typeof(AuthoringError), typeof(PublishedDraft), typeof(DraftFile), typeof(DraftFileText), typeof(SaveFileRequest), typeof(HistoryStep), typeof(PresetInfo), typeof(ApplyPresetRequest), typeof(HostRecording), typeof(Regraded), typeof(SimReadings), typeof(EngineInfo), typeof(LessonSummary), typeof(AddLessonRequest)];

    [Fact]
    public void The_web_librarys_types_match_the_constructors()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "PositiveRate.slnx"))) dir = dir.Parent;
        var file = Path.Combine(dir.FullName, "web", "projects", "authoring", "src", "lib", "contracts.ts");

        var generated = TypeScriptContracts.Generate(Roots);
        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, generated);
        }

        Assert.True(File.Exists(file) && File.ReadAllText(file) == generated,
            "web/projects/authoring/src/lib/contracts.ts is out of date. Run: UPDATE_SNAPSHOTS=1 dotnet test tests/PositiveRate.Server.Tests --filter Authoring");
    }

    private static async Task<List<string?>> CourseIdsAsync(TestSchool school) =>
        [.. (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("courses").EnumerateArray().Select(c => c.GetProperty("manifest").GetProperty("id").GetString())];
}
