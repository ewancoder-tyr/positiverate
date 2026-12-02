using System.Net;
using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Server.Tests;

public class SchoolApiTests
{
    private static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString()!;
    }

    [Fact]
    public async Task Nothing_is_connected_until_a_connector_sends_telemetry()
    {
        await using var school = await TestSchool.StartAsync();

        Assert.False((await school.LiveAsync()).GetProperty("connected").GetBoolean());
        var refused = await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exercises/straight-level/attempts", new { autoEnd = false });
        Assert.Contains("No flight is connected", await ErrorAsync(refused, HttpStatusCode.Conflict), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_connector_on_another_protocol_version_is_rejected()
    {
        await using var school = await TestSchool.StartAsync();

        var socket = await school.ConnectAsync(ProtocolInfo.Version + 1);

        Assert.IsType<RejectedMessage>(await TestSchool.ReceiveAsync(socket));
    }

    [Fact]
    public async Task Another_web_site_cannot_show_the_schools_pages_inside_its_own()
    {
        await using var school = await TestSchool.StartAsync();

        using var answer = await school.Http.GetAsync("/api/engine");

        Assert.Equal("SAMEORIGIN", answer.Headers.GetValues("X-Frame-Options").Single());
        Assert.Equal("frame-ancestors 'self'", answer.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Theory]
    [InlineData("http://localhost:4300", false)]
    [InlineData("http://127.0.0.1:4300", false)]
    [InlineData("http://[::1]:4300", false)]
    [InlineData("http://*:4300", true)]
    [InlineData("http://+:4300", true)]
    [InlineData("http://0.0.0.0:4300", true)]
    [InlineData("http://192.168.1.20:4300", true)]
    [InlineData("http://localhost:4300;http://*:4301", true)]
    [InlineData(null, false)]
    public void The_school_is_open_to_the_network_only_when_its_address_says_so(string? urls, bool open) =>
        Assert.Equal(open, NetworkHosts.OpenToNetwork(urls));

    [Fact]
    public async Task Another_web_site_cannot_change_anything()
    {
        await using var school = await TestSchool.StartAsync();

        async Task<HttpResponseMessage> PostFromAsync(string origin)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/profile/reset");
            request.Headers.Add("Origin", origin);
            return await school.Http.SendAsync(request);
        }

        var foreign = await PostFromAsync("https://example.com");
        Assert.Contains("another web site", await ErrorAsync(foreign, HttpStatusCode.Forbidden), StringComparison.Ordinal);
        Assert.True((await PostFromAsync(school.Http.BaseAddress!.GetLeftPart(UriPartial.Authority))).IsSuccessStatusCode);
        Assert.True((await school.Http.PostAsync("/api/profile/reset", null)).IsSuccessStatusCode);
    }

    [Fact]
    public async Task A_web_page_cannot_pose_as_a_connector()
    {
        await using var school = await TestSchool.StartAsync();
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Origin", "https://example.com");

        await Assert.ThrowsAsync<WebSocketException>(() =>
            socket.ConnectAsync(new UriBuilder(school.Http.BaseAddress!) { Scheme = "ws", Path = "/ingest" }.Uri, CancellationToken.None));
    }

    [Fact]
    public async Task The_syllabus_is_served_with_every_exercise_complete()
    {
        await using var school = await TestSchool.StartAsync();

        var exercises = (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/syllabus")).GetProperty("exercises").EnumerateArray().ToList();

        Assert.Equal(TestSchool.Course.All.Count, exercises.Count);
        Assert.True(exercises.Count > 50);
        var level = exercises.Single(e => e.GetProperty("exerciseId").GetString() == "straight-level");
        var task = level.GetProperty("tasks")[0];
        Assert.Equal("sequence", task.GetProperty("pattern").GetProperty("kind").GetString());
        Assert.Equal("near", task.GetProperty("pattern").GetProperty("steps")[0].GetProperty("conditions")[0].GetProperty("op").GetString());
        Assert.All(task.GetProperty("checks").EnumerateArray(), c => Assert.False(string.IsNullOrEmpty(c.GetProperty("type").GetString())));
    }

    /// <summary>On the ground: up to 21 knots, then braked evenly to a stop at 2 knots a second, held straight.</summary>
    /// <param name="from">Seconds after the first: a second stop flown right after the first goes on from where it ended.</param>
    private static IEnumerable<TelemetrySample> GentleStop(int from = 0)
    {
        var speed = 0.0;
        for (var i = 1; i <= 300; i++)
        {
            var t = i + from * 10;
            var braking = i > 100;
            speed = braking ? Math.Max(0, speed - 0.2) : Math.Min(21, speed + 0.3);
            yield return new TelemetrySample
            {
                SimTimeS = 100 + t * 0.1, WallTimeMs = 1_700_000_000_000 + t * 100, PitchDeg = 0, BankDeg = 0, HeadingDegMag = 90, GroundSpeedKt = speed,
                LeftBrakeRatio = braking ? 0.3 : 0, RightBrakeRatio = braking ? 0.3 : 0, ThrottleRatio = braking ? 0 : 0.5,
                OnGround = true, Paused = false, SimRate = 1, AircraftIcao = "C172",
            };
        }
    }

    [Fact]
    public async Task Precision_practice_is_scored_from_the_best_try_at_each_part()
    {
        await using var school = await TestSchool.StartAsync();
        var syllabus = await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/syllabus");
        Assert.Contains("braking", syllabus.GetProperty("practice").EnumerateArray().Select(l => l.GetProperty("id").GetString()));
        Assert.DoesNotContain("braking", syllabus.GetProperty("lessons").EnumerateArray().Select(l => l.GetProperty("id").GetString()));

        var before = (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/practice"))[0];
        Assert.Equal(0, before.GetProperty("score").GetDouble());
        Assert.Equal(10, before.GetProperty("drills").GetArrayLength());

        var socket = await school.ConnectAsync();
        Assert.IsType<WelcomeMessage>(await TestSchool.ReceiveAsync(socket));
        var samples = GentleStop().ToList();
        await school.FlyAsync(socket, samples.Take(5));
        var started = await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exercises/braking/attempts", new { autoEnd = false, partId = "gentle" });
        started.EnsureSuccessStatusCode();
        var id = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        await school.FlyAsync(socket, samples.Skip(5));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).StatusCode);

        var after = (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/practice"))[0];
        var gentle = after.GetProperty("drills").EnumerateArray().Single(d => d.GetProperty("partId").GetString() == "gentle");
        Assert.True(gentle.GetProperty("best").GetDouble() > 90);
        Assert.Equal(1, gentle.GetProperty("tries").GetInt32());
        Assert.Equal(1, gentle.GetProperty("history").GetArrayLength());
        Assert.Equal(gentle.GetProperty("best").GetDouble(), gentle.GetProperty("form").GetDouble());
        // One part of ten flown well: the skill has a long way to go, and says so.
        Assert.InRange(after.GetProperty("score").GetDouble(), 8.5, 10);
        Assert.Equal(after.GetProperty("score").GetDouble(), after.GetProperty("form").GetDouble());

        // A practice lesson can be ticked like any other, and deleting the recording takes the score back.
        Assert.True((await school.Http.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/braking", new { done = true })).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/attempts/{id}")).StatusCode);
        Assert.Equal(0, (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/practice"))[0].GetProperty("score").GetDouble());
    }

    [Fact]
    public async Task A_drill_says_its_score_and_starts_again_by_itself_and_every_try_counts()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        Assert.IsType<WelcomeMessage>(await TestSchool.ReceiveAsync(socket));
        var first = GentleStop().ToList();
        await school.FlyAsync(socket, first.Take(5));
        var started = await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exercises/braking/attempts", new { autoEnd = true, partId = "gentle" });
        started.EnsureSuccessStatusCode();
        var id = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        await school.FlyAsync(socket, first.Skip(5));

        var live = await school.LiveAsync();
        var attempt = live.GetProperty("attempt");
        // Not done and waiting: the next try is already being flown, with no press.
        Assert.False(attempt.GetProperty("done").GetBoolean());
        Assert.Equal(2, attempt.GetProperty("tryNumber").GetInt32());
        var scores = attempt.GetProperty("drillScores").EnumerateArray().Select(s => s.GetDouble()).ToList();
        Assert.Single(scores);
        Assert.Contains(live.GetProperty("prompts").EnumerateArray(), p => p.GetProperty("text").GetString() == DrillScore.Line(scores[0]));

        await school.FlyAsync(socket, GentleStop(from: 31));
        Assert.Equal(2, (await school.LiveAsync()).GetProperty("attempt").GetProperty("drillScores").GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).StatusCode);

        // The third try was begun and never flown, so it doesn't count.
        var gentle = (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/practice"))[0].GetProperty("drills").EnumerateArray().Single(d => d.GetProperty("partId").GetString() == "gentle");
        Assert.Equal(2, gentle.GetProperty("tries").GetInt32());
        Assert.Equal(2, gentle.GetProperty("history").GetArrayLength());
    }

    [Fact]
    public void Every_drill_score_is_a_line_the_school_can_say()
    {
        Assert.Equal("Eighty-two. Again.", DrillScore.Line(81.6));
        Assert.Equal("One hundred. Again.", DrillScore.Line(100));
        Assert.Equal("Seventy. Again.", DrillScore.Line(70.2));
        Assert.Equal("Again.", DrillScore.Line(null));
        Assert.Equal(102, DrillScore.All.Distinct().Count());
    }

    [Fact]
    public async Task A_recorded_flight_is_graded_marked_regraded_and_logged()
    {
        await using var school = await TestSchool.StartAsync();
        var recording = TestSchool.Recording("straight-level-1");
        var socket = await school.ConnectAsync();
        Assert.IsType<WelcomeMessage>(await TestSchool.ReceiveAsync(socket));

        await school.FlyAsync(socket, recording.Take(5));
        var live = await school.LiveAsync();
        Assert.True(live.GetProperty("connected").GetBoolean());
        Assert.Equal("Test aircraft", live.GetProperty("aircraft").GetString());

        var id = await school.StartAsync("straight-level");
        var second = await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exercises/straight-level/attempts", new { autoEnd = false });
        Assert.Contains("already running", await ErrorAsync(second, HttpStatusCode.Conflict), StringComparison.Ordinal);

        await school.FlyAsync(socket, recording.Skip(5));
        var attempt = (await school.LiveAsync()).GetProperty("attempt");
        Assert.Equal(id, attempt.GetProperty("id").GetString());
        Assert.True(attempt.GetProperty("grade").GetProperty("tasks").GetArrayLength() > 0);
        Assert.Equal(attempt.GetProperty("grade").GetProperty("tasks").GetArrayLength(), attempt.GetProperty("guide").GetArrayLength());

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).StatusCode);
        var detail = await school.AttemptAsync(id);
        Assert.Equal("finished", detail.GetProperty("status").GetString());
        Assert.True(detail.GetProperty("samples").GetArrayLength() > 400);
        Assert.True(detail.GetProperty("samples")[0].GetProperty("values").TryGetProperty("altitudeFtMsl", out _));
        Assert.Contains("altitudeFtMsl", detail.GetProperty("fields").EnumerateArray().Select(f => f.GetString()));
        var task = detail.GetProperty("grade").GetProperty("tasks")[0];
        var taskId = task.GetProperty("taskId").GetString();

        var listed = await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/exercises/straight-level/attempts");
        Assert.Equal(id, listed[0].GetProperty("id").GetString());

        var passing = task.GetProperty("checks").EnumerateArray().First(c => c.GetProperty("status").GetString() == "pass").GetProperty("id").GetString();
        var refused = await school.Http.PutAsJsonAsync($"/api/attempts/{id}/marks", new { kind = "waiver", @try = 1, taskId, itemId = passing, value = true });
        Assert.Contains("Only a failed check", await ErrorAsync(refused, HttpStatusCode.BadRequest), StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/regrade", null)).StatusCode);
        var regraded = await school.AttemptAsync(id);
        Assert.Equal(detail.GetProperty("grade").GetRawText(), regraded.GetProperty("grade").GetRawText());

        var series = await school.Http.GetFromJsonAsync<JsonElement>($"/api/attempts/{id}/series?field=airspeedKt");
        Assert.True(series.GetArrayLength() > 400);
        Assert.Equal(HttpStatusCode.BadRequest, (await school.Http.GetAsync($"/api/attempts/{id}/series?field=nonsense")).StatusCode);
        var replay = await school.Http.GetFromJsonAsync<JsonElement>($"/api/attempts/{id}/replay");
        Assert.True(replay.GetArrayLength() > 200);
        Assert.True(replay[0].TryGetProperty("latitudeDeg", out _));
        var compare = await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/exercises/straight-level/compare");
        Assert.Equal(1, compare.GetProperty("count").GetInt32());
        Assert.True(compare.GetProperty("attempts")[0].GetProperty("tasks").GetProperty(taskId!).GetProperty("altitudeFtMsl").GetArrayLength() > 10);

        var logbook = await school.Http.GetFromJsonAsync<JsonElement>("/api/logbook");
        var entry = Assert.Single(logbook.GetProperty("entries").EnumerateArray());
        Assert.Equal(id, entry.GetProperty("id").GetString());
        Assert.Equal(TestSchool.CourseId, entry.GetProperty("courseId").GetString());
        Assert.Equal("Straight-and-level flight", entry.GetProperty("lesson").GetString());
        // What our course asks for is counted from its lines: a lesson not flown solo is time with the instructor.
        var asked = Assert.Single(logbook.GetProperty("perCourse").EnumerateArray(), r => r.GetProperty("courseId").GetString() == TestSchool.CourseId);
        Assert.Equal(TestSchool.CourseId, asked.GetProperty("courseId").GetString());
        var items = asked.GetProperty("items").EnumerateArray().ToDictionary(i => i.GetProperty("id").GetString()!);
        Assert.Equal(40, items["total"].GetProperty("required").GetDouble());
        Assert.Equal("hours", items["total"].GetProperty("unit").GetString());
        Assert.Equal(items["total"].GetProperty("done").GetDouble(), items["dual"].GetProperty("done").GetDouble());
        Assert.Equal(0, items["solo"].GetProperty("done").GetDouble());
        Assert.False(entry.TryGetProperty("solo", out var solo) && solo.GetBoolean());
        // With no course chosen the hours are the pilot's, as the courses shown ask for them (an unfinished course is not shown, ShownCourses).
        var once = logbook.GetProperty("requirements").EnumerateArray().ToList();
        Assert.Equal(["total", "dual", "solo"], once.Select(i => i.GetProperty("id").GetString()));
        Assert.Equal(items["total"].GetProperty("done").GetDouble(), once[0].GetProperty("done").GetDouble());
        Assert.Equal([TestSchool.CourseId], logbook.GetProperty("perCourse").EnumerateArray().Select(r => r.GetProperty("courseId").GetString()));

        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync("/api/attempts/unknown")).StatusCode);
    }

    [Fact]
    public async Task Marks_are_kept_per_try_and_never_change_the_grade()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        // Level for 25 s: straight and level is established, the 30 s hold is not done, so its check fails.
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var id = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 25));
        await school.Http.PostAsync($"/api/attempts/{id}/finish", null);
        var before = await school.AttemptAsync(id);
        Assert.False(before.GetProperty("summary").GetProperty("passed").GetBoolean());
        var task = before.GetProperty("grade").GetProperty("tasks")[1];
        var failed = task.GetProperty("checks").EnumerateArray().Where(c => c.GetProperty("status").GetString() == "fail").Select(c => c.GetProperty("id").GetString()).ToList();
        Assert.NotEmpty(failed);

        JsonElement marked = default;
        foreach (var itemId in failed)
            marked = await JsonAsync(await school.Http.PutAsJsonAsync($"/api/attempts/{id}/marks", new { kind = "waiver", @try = 1, taskId = "main", itemId, value = true }));

        Assert.True(marked.GetProperty("summary").GetProperty("passed").GetBoolean());
        Assert.Equal(failed.Count, marked.GetProperty("marks").GetArrayLength());
        var after = await school.AttemptAsync(id);
        Assert.Equal(before.GetProperty("grade").GetRawText(), after.GetProperty("grade").GetRawText());
        Assert.False(after.GetProperty("grade").GetProperty("passed").GetBoolean());

        var undone = await JsonAsync(await school.Http.PutAsJsonAsync($"/api/attempts/{id}/marks", new { kind = "waiver", @try = 1, taskId = "main", itemId = failed[0], value = false }));
        Assert.False(undone.GetProperty("summary").GetProperty("passed").GetBoolean());
        Assert.Equal(failed.Count - 1, undone.GetProperty("marks").GetArrayLength());
    }

    [Fact]
    public async Task The_instructor_prompts_come_from_the_server_once_each_and_start_over_on_another_try()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var id = await school.StartAsync("straight-level");

        // The opening, then the pause in which it is held, then the first call of the maneuver.
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 20));
        var live = await school.LiveAsync();
        var prompts = live.GetProperty("prompts").EnumerateArray().Select(p => p.GetProperty("text").GetString()).ToList();
        Assert.Equal(2, prompts.Count);
        Assert.Equal(prompts.Distinct().Count(), prompts.Count);
        Assert.Equal(1, live.GetProperty("attempt").GetProperty("guide")[0].GetProperty("current").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/new-try", null)).StatusCode);
        await school.FlyAsync(socket, TestSchool.LevelFlight(121, 3));
        live = await school.LiveAsync();
        Assert.Equal(2, live.GetProperty("attempt").GetProperty("tryNumber").GetInt32());
        Assert.Equal(3, live.GetProperty("prompts").GetArrayLength());
        Assert.Equal(prompts[0], live.GetProperty("prompts")[2].GetProperty("text").GetString());

        await school.Http.PostAsync($"/api/attempts/{id}/finish", null);
        Assert.Equal(2, (await school.AttemptAsync(id)).GetProperty("grade").GetProperty("tries").GetArrayLength());
    }

    [Fact]
    public async Task A_canceled_recording_is_not_graded_or_kept_and_another_can_begin()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var id = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 3));

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/discard", null)).StatusCode);

        Assert.False((await school.LiveAsync()).TryGetProperty("attempt", out _));
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/attempts/{id}")).StatusCode);
        Assert.Equal(0, (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/exercises/straight-level/attempts")).GetArrayLength());
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.PostAsync($"/api/attempts/{id}/discard", null)).StatusCode);

        var next = await school.StartAsync("straight-level");
        await school.Http.PostAsync($"/api/attempts/{next}/finish", null);
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.PostAsync($"/api/attempts/{next}/discard", null)).StatusCode);
        Assert.Equal("finished", (await school.AttemptAsync(next)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_continued_recording_is_stored_as_two_and_shown_marked_and_deleted_as_one_even_across_flights()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var id = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 5));
        await school.Http.PostAsync($"/api/attempts/{id}/finish", null);

        // Another flight, as after restarting the sim: its clock starts again, below where the first sitting ended.
        socket.Abort();
        await TestSchool.UntilAsync(async () => !(await school.LiveAsync()).GetProperty("connected").GetBoolean());
        var other = await school.ConnectAsync();
        await school.FlyAsync(other, TestSchool.LevelFlight(50, 1));

        var resumed = await school.Http.PostAsJsonAsync($"/api/attempts/{id}/resume", new { partId = "main" });
        var second = (await resumed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        Assert.NotEqual(id, second);
        await school.FlyAsync(other, TestSchool.LevelFlight(51, 5));
        Assert.Equal(second, (await school.LiveAsync()).GetProperty("attempt").GetProperty("id").GetString());
        await school.Http.PostAsync($"/api/attempts/{second}/finish", null);

        // One recording to the student, whichever sitting it is asked for by.
        var list = await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/exercises/straight-level/attempts");
        Assert.Equal(1, list.GetArrayLength());
        Assert.Equal(id, list[0].GetProperty("id").GetString());
        // Neither sitting finished the part, so the list counts the one try a debrief would show, not both.
        Assert.Equal(1, list[0].GetProperty("tries").GetInt32());
        foreach (var asked in new[] { id, second })
        {
            var whole = await school.AttemptAsync(asked);
            Assert.Equal(id, whole.GetProperty("id").GetString());
            Assert.Equal(2, whole.GetProperty("sittings").GetInt32());
            var tries = whole.GetProperty("grade").GetProperty("tries");
            Assert.Equal([1, 2], tries.EnumerateArray().Select(t => t.GetProperty("number").GetInt32()));
            // The second sitting follows the first on the timeline, although its own clock began lower.
            Assert.True(tries[1].GetProperty("startS").GetDouble() > tries[0].GetProperty("endS").GetDouble());
            var times = whole.GetProperty("samples").EnumerateArray().Select(x => x.GetProperty("t").GetDouble()).ToList();
            Assert.Equal(times.Order(), times);
        }

        // A mark on the second try is kept with the second sitting, as its own first try, and read back on the whole as the second.
        var secondTry = (await school.AttemptAsync(id)).GetProperty("grade").GetProperty("tries")[1].GetProperty("grade").GetProperty("tasks").EnumerateArray()
            .SelectMany(t => t.GetProperty("checks").EnumerateArray().Select(c => (Task: t.GetProperty("taskId").GetString(), Check: c)))
            .First(x => x.Check.GetProperty("status").GetString() == "fail");
        var mark = new { kind = "waiver", @try = 2, taskId = secondTry.Task, itemId = secondTry.Check.GetProperty("id").GetString(), value = true };
        Assert.True((await school.Http.PutAsJsonAsync($"/api/attempts/{id}/marks", mark)).IsSuccessStatusCode);
        Assert.Equal(2, (await school.AttemptAsync(second)).GetProperty("marks")[0].GetProperty("try").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await school.Http.PutAsJsonAsync($"/api/attempts/{id}/marks", mark with { @try = 3 })).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/attempts/{second}")).StatusCode);
        Assert.Equal(0, (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/exercises/straight-level/attempts")).GetArrayLength());
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/attempts/{id}")).StatusCode);
    }

    [Fact]
    public async Task A_finished_recording_can_be_deleted_and_a_running_one_cannot()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var kept = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 3));
        await school.Http.PostAsync($"/api/attempts/{kept}/finish", null);
        var gone = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(104, 3));

        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.DeleteAsync($"/api/attempts/{gone}")).StatusCode);
        await school.Http.PostAsync($"/api/attempts/{gone}/finish", null);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/attempts/{gone}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/attempts/{gone}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.DeleteAsync($"/api/attempts/{gone}")).StatusCode);
        var listed = await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/exercises/straight-level/attempts");
        Assert.Equal(kept, Assert.Single(listed.EnumerateArray()).GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.OK, (await school.Http.GetAsync("/api/logbook")).StatusCode);
    }

    [Fact]
    public async Task A_skipped_step_is_recorded_as_skipped_and_survives_a_regrade()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var id = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 3));

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsJsonAsync($"/api/attempts/{id}/skip-step", new { taskId = "establish", stepId = "level" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.PostAsJsonAsync($"/api/attempts/{id}/skip-step", new { taskId = "establish", stepId = "level" })).StatusCode);
        await school.FlyAsync(socket, TestSchool.LevelFlight(104, 35));
        await school.Http.PostAsync($"/api/attempts/{id}/finish", null);

        string StepStatus(JsonElement attempt) => attempt.GetProperty("grade").GetProperty("tasks")[0].GetProperty("checks")[0].GetProperty("status").GetString()!;
        Assert.Equal("not-checked", StepStatus(await school.AttemptAsync(id)));
        await school.Http.PostAsync($"/api/attempts/{id}/regrade", null);
        Assert.Equal("not-checked", StepStatus(await school.AttemptAsync(id)));
    }

    [Fact]
    public async Task A_recording_ends_itself_twenty_seconds_after_everything_is_done_only_when_asked_to()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var manual = await school.StartAsync("straight-level", autoEnd: false);
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 120));
        // Without it, a passed lesson goes straight on to another try.
        var attempt = (await school.LiveAsync()).GetProperty("attempt");
        Assert.False(attempt.GetProperty("done").GetBoolean());
        Assert.True(attempt.GetProperty("tryNumber").GetInt32() > 1);
        Assert.Equal(manual, attempt.GetProperty("id").GetString());
        await school.Http.PostAsync($"/api/attempts/{manual}/finish", null);

        var automatic = await school.StartAsync("straight-level", autoEnd: true);
        await school.FlyAsync(socket, TestSchool.LevelFlight(221, 60));
        Assert.Equal(automatic, (await school.LiveAsync()).GetProperty("attempt").GetProperty("id").GetString());

        await school.FlyAsync(socket, TestSchool.LevelFlight(281, 10));
        Assert.False((await school.LiveAsync()).TryGetProperty("attempt", out _));
        Assert.Equal("finished", (await school.AttemptAsync(automatic)).GetProperty("status").GetString());
    }

    [Fact]
    public async Task Every_try_is_graded_and_a_pass_goes_on_by_itself_one_level_up()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var id = await school.StartAsync("straight-level", climb: true);
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 120));

        var live = await school.LiveAsync();
        var attempt = live.GetProperty("attempt");
        Assert.False(attempt.GetProperty("done").GetBoolean());
        // Smooth flight passes again at each level, so two minutes climb more than one.
        var passed = attempt.GetProperty("passedLevel").GetInt32();
        Assert.True(passed >= 1);
        Assert.Equal(passed + 1, attempt.GetProperty("level").GetInt32());
        Assert.True(attempt.GetProperty("last").GetProperty("passed").GetBoolean());
        var said = live.GetProperty("prompts").EnumerateArray().Select(p => p.GetProperty("text").GetString()).ToList();
        Assert.Contains("Passed. The lesson is passed: end when you like and move on to the next lesson. Staying is optional. Level two starts now, with tighter limits, and a pass counts for it.", said);
        // How the try went is heard to its end: the next try's first call waits for it.
        Assert.True(live.GetProperty("prompts").EnumerateArray().First(p => p.GetProperty("text").GetString()!.StartsWith("Passed. The lesson", StringComparison.Ordinal)).GetProperty("inFull").GetBoolean());

        await school.Http.PostAsync($"/api/attempts/{id}/finish", null);
        var grade = (await school.AttemptAsync(id)).GetProperty("grade");
        Assert.True(grade.GetProperty("passed").GetBoolean());
        Assert.Equal(1, grade.GetProperty("tries")[0].GetProperty("grade").GetProperty("level").GetInt32());
        Assert.Equal(2, grade.GetProperty("tries")[1].GetProperty("grade").GetProperty("level").GetInt32());
    }

    [Fact]
    public async Task Losing_the_connector_ends_the_recording()
    {
        await using var school = await TestSchool.StartAsync();
        var recording = TestSchool.Recording("straight-level-1");
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, recording.Take(50));
        var id = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, recording.Skip(50).Take(100));

        socket.Abort();

        await TestSchool.UntilAsync(async () => !(await school.LiveAsync()).GetProperty("connected").GetBoolean());
        // The flight is gone from the live state a moment before its recording is closed.
        await TestSchool.UntilAsync(async () => (await school.AttemptAsync(id)).GetProperty("status").GetString() == "finished");
    }

    [Fact]
    public async Task The_live_stream_pushes_the_state_when_it_changes()
    {
        await using var school = await TestSchool.StartAsync();
        using var stream = new ClientWebSocket();
        await stream.ConnectAsync(new UriBuilder(school.Http.BaseAddress!) { Scheme = "ws", Path = "/api/live/stream" }.Uri, CancellationToken.None);

        async Task<JsonElement> NextAsync()
        {
            var buffer = new byte[64 * 1024];
            var received = await stream.ReceiveAsync(buffer, CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10));
            Assert.True(received.EndOfMessage);
            return JsonSerializer.Deserialize<JsonElement>(buffer.AsSpan(0, received.Count));
        }

        Assert.False((await NextAsync()).GetProperty("connected").GetBoolean());

        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 2));

        Assert.True((await NextAsync()).GetProperty("connected").GetBoolean());
    }

    [Fact]
    public async Task The_live_stream_refuses_another_web_site()
    {
        await using var school = await TestSchool.StartAsync();
        using var stream = new ClientWebSocket();
        stream.Options.SetRequestHeader("Origin", "http://elsewhere.example");

        await Assert.ThrowsAsync<WebSocketException>(() =>
            stream.ConnectAsync(new UriBuilder(school.Http.BaseAddress!) { Scheme = "ws", Path = "/api/live/stream" }.Uri, CancellationToken.None));
    }

    [Fact]
    public async Task The_strictness_profile_is_saved_validated_and_reset()
    {
        await using var school = await TestSchool.StartAsync();

        var profile = await school.Http.GetFromJsonAsync<JsonElement>("/api/profile");
        Assert.Equal("ppl", profile.GetProperty("active").GetString());

        var bad = await school.Http.PutAsJsonAsync("/api/profile", new { active = "missing", profiles = profile.GetProperty("profiles") });
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        var saved = await JsonAsync(await school.Http.PutAsJsonAsync("/api/profile", new { active = "strict", profiles = profile.GetProperty("profiles") }));
        Assert.Equal("strict", saved.GetProperty("active").GetString());

        var reset = await JsonAsync(await school.Http.PostAsync("/api/profile/reset", null));
        Assert.Equal("ppl", reset.GetProperty("active").GetString());
    }

    [Fact]
    public async Task Clearing_the_data_needs_the_confirmation_word_and_removes_finished_flights()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var id = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 5));
        socket.Abort();
        await TestSchool.UntilAsync(async () => !(await school.LiveAsync()).GetProperty("connected").GetBoolean());

        Assert.Equal(HttpStatusCode.BadRequest, (await school.Http.PostAsJsonAsync("/api/data/clear", new { confirm = "yes" })).StatusCode);
        var cleared = await JsonAsync(await school.Http.PostAsJsonAsync("/api/data/clear", new { confirm = "DELETE" }));

        Assert.Equal(1, cleared.GetProperty("deletedFlights").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/attempts/{id}")).StatusCode);
        Assert.Empty(Directory.GetFiles(Path.Combine(school.DataDir, "telemetry")));
    }

    [Fact]
    public async Task Progress_and_preferences_are_kept_by_the_server_and_announced_to_every_device()
    {
        await using var school = await TestSchool.StartAsync();
        using var tablet = school.AnotherDevice();

        var fresh = await school.Http.GetFromJsonAsync<JsonElement>("/api/student");
        Assert.Empty(fresh.GetProperty("done").EnumerateObject());
        Assert.True(fresh.GetProperty("preferences").GetProperty("lockLessons").GetBoolean());
        var before = (await tablet.GetFromJsonAsync<JsonElement>("/api/live")).GetProperty("studentVersion").GetInt32();

        await JsonAsync(await school.Http.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/straight-level", new { done = true, at = "2026-11-01T10:00:00+00:00" }));
        // Done again, it keeps the date it was first done.
        await JsonAsync(await school.Http.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/straight-level", new { done = true }));
        await JsonAsync(await school.Http.PutAsJsonAsync("/api/student/preferences", new { lockLessons = false, welcomed = true, autoEnd = true }));

        var seen = await tablet.GetFromJsonAsync<JsonElement>("/api/student");
        Assert.Equal(new DateTimeOffset(2026, 11, 1, 10, 0, 0, TimeSpan.Zero), seen.GetProperty("done").GetProperty("straight-level").GetDateTimeOffset());
        Assert.False(seen.GetProperty("preferences").GetProperty("lockLessons").GetBoolean());
        Assert.True(seen.GetProperty("preferences").GetProperty("autoEnd").GetBoolean());
        Assert.True((await tablet.GetFromJsonAsync<JsonElement>("/api/live")).GetProperty("studentVersion").GetInt32() > before);

        await JsonAsync(await tablet.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/straight-level", new { done = false }));
        Assert.Empty((await school.Http.GetFromJsonAsync<JsonElement>("/api/student")).GetProperty("done").EnumerateObject());
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/no-such-lesson", new { done = true })).StatusCode);

        await JsonAsync(await school.Http.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/straight-level", new { done = true }));
        await JsonAsync(await school.Http.PostAsJsonAsync("/api/data/clear", new { confirm = "DELETE" }));
        var cleared = await tablet.GetFromJsonAsync<JsonElement>("/api/student");
        Assert.Empty(cleared.GetProperty("done").EnumerateObject());
        Assert.True(cleared.GetProperty("preferences").GetProperty("lockLessons").GetBoolean());
    }

    [Fact]
    public async Task The_device_with_the_controls_is_the_only_one_that_can_change_anything()
    {
        await using var school = await TestSchool.StartAsync();
        using var tablet = school.AnotherDevice();
        tablet.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Linux; Android 14; Tablet) Chrome/130.0");

        async Task<JsonElement> ControlAsync(HttpClient device) => (await device.GetFromJsonAsync<JsonElement>("/api/live")).GetProperty("control");

        Assert.False((await ControlAsync(tablet)).GetProperty("held").GetBoolean());
        Assert.Equal(HttpStatusCode.NoContent, (await tablet.PostAsync("/api/control/take", null)).StatusCode);

        Assert.True((await ControlAsync(tablet)).GetProperty("mine").GetBoolean());
        var watching = await ControlAsync(school.Http);
        Assert.True(watching.GetProperty("held").GetBoolean());
        Assert.False(watching.GetProperty("mine").GetBoolean());
        Assert.Equal("an Android tablet", watching.GetProperty("holderName").GetString());

        // The other device can read everything, and change nothing: not the progress, not the controls themselves.
        Assert.True((await school.Http.GetAsync("/api/student")).IsSuccessStatusCode);
        var refused = await school.Http.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/straight-level", new { done = true });
        Assert.Contains("read-only: the controls are with an Android tablet", await ErrorAsync(refused, HttpStatusCode.Forbidden), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Forbidden, (await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exercises/straight-level/attempts", new { autoEnd = false })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await school.Http.PostAsync("/api/courses/positive-rate-ppl/exercises/straight-level/setup", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await school.Http.PostAsync("/api/control/take", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await school.Http.PostAsync("/api/control/release", null)).StatusCode);

        await JsonAsync(await tablet.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/straight-level", new { done = true }));
        Assert.Equal(HttpStatusCode.NoContent, (await tablet.PostAsync("/api/control/release", null)).StatusCode);

        Assert.False((await ControlAsync(school.Http)).GetProperty("held").GetBoolean());
        await JsonAsync(await school.Http.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/straight-level", new { done = false }));
    }

    [Fact]
    public async Task The_school_answers_to_addresses_and_its_own_name_only()
    {
        await using var school = await TestSchool.StartAsync();

        async Task<HttpStatusCode> AskAsync(string host)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/api/live");
            request.Headers.Host = host;
            return (await school.Http.SendAsync(request)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.OK, await AskAsync("192.168.1.20:4300"));
        Assert.Equal(HttpStatusCode.OK, await AskAsync("[fe80::1]:4300"));
        Assert.Equal(HttpStatusCode.OK, await AskAsync("localhost:4300"));
        Assert.Equal(HttpStatusCode.OK, await AskAsync(Environment.MachineName));
        // A name someone else has pointed at this computer.
        Assert.Equal(HttpStatusCode.Forbidden, await AskAsync("school.example.com"));
    }

    [Fact]
    public async Task A_stage_with_an_exam_can_be_marked_done_without_sitting_it()
    {
        await using var school = await TestSchool.StartAsync();

        var marked = await school.Http.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/milestone-01", new { done = true });
        Assert.Equal(HttpStatusCode.OK, marked.StatusCode);
        Assert.True((await school.Http.GetFromJsonAsync<JsonElement>("/api/student")).GetProperty("done").TryGetProperty("milestone-01", out _));
        Assert.Empty((await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/exams/stage-01")).GetProperty("sittings").EnumerateArray());
    }

    [Fact]
    public async Task A_stage_is_finished_by_passing_its_exam()
    {
        await using var school = await TestSchool.StartAsync();
        var exam = TestSchool.Course.FindExam("stage-01")!;
        object Answers(int wrong) => new
        {
            version = exam.Version,
            chosen = exam.Questions.Select((q, i) => (q.Id, Chosen: q.Options.Where(o => o.Correct == i >= wrong).Take(i >= wrong ? 9 : 1).Select(o => o.Id).ToArray()))
                .ToDictionary(q => q.Id, q => q.Chosen),
        };

        var paper = await school.Http.GetStringAsync("/api/courses/positive-rate-ppl/exams/stage-01");
        Assert.DoesNotContain("\"correct\"", paper, StringComparison.Ordinal);
        Assert.DoesNotContain("\"why\"", paper, StringComparison.Ordinal);

        var failed = await JsonAsync(await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exams/stage-01/sittings", Answers(wrong: exam.Questions.Count)));
        Assert.False(failed.GetProperty("result").GetProperty("passed").GetBoolean());
        Assert.Equal(0, failed.GetProperty("result").GetProperty("correct").GetInt32());
        Assert.Empty((await school.Http.GetFromJsonAsync<JsonElement>("/api/student")).GetProperty("done").EnumerateObject());

        var before = (await school.LiveAsync()).GetProperty("studentVersion").GetInt32();
        var passed = await JsonAsync(await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exams/stage-01/sittings", Answers(wrong: 2)));
        Assert.True(passed.GetProperty("result").GetProperty("passed").GetBoolean());
        Assert.Equal(exam.Questions.Count - 2, passed.GetProperty("result").GetProperty("correct").GetInt32());
        Assert.True((await school.Http.GetFromJsonAsync<JsonElement>("/api/student")).GetProperty("done").TryGetProperty("milestone-01", out _));
        Assert.True((await school.LiveAsync()).GetProperty("studentVersion").GetInt32() > before);

        var standing = await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/exams/stage-01");
        Assert.True(standing.GetProperty("passed").GetBoolean());
        Assert.Equal([true, false], standing.GetProperty("sittings").EnumerateArray().Select(s => s.GetProperty("passed").GetBoolean()));
        var again = await school.Http.GetFromJsonAsync<JsonElement>($"/api/exams/sittings/{passed.GetProperty("id").GetString()}");
        Assert.NotNull(again.GetProperty("result").GetProperty("questions")[0].GetProperty("why").GetString());

        var stale = await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exams/stage-01/sittings", new { version = exam.Version + 1, chosen = new Dictionary<string, string[]>() });
        Assert.Contains("has changed", await ErrorAsync(stale, HttpStatusCode.Conflict), StringComparison.Ordinal);
        var unknown = await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exams/stage-01/sittings", new { version = exam.Version, chosen = new Dictionary<string, string[]> { ["nope"] = ["a"] } });
        Assert.Contains("no question", await ErrorAsync(unknown, HttpStatusCode.BadRequest), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync("/api/courses/positive-rate-ppl/exams/no-such-exam")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync("/api/exams/sittings/nope")).StatusCode);

        await JsonAsync(await school.Http.PostAsJsonAsync("/api/data/clear", new { confirm = "DELETE" }));
        Assert.Empty((await school.Http.GetFromJsonAsync<JsonElement>("/api/courses/positive-rate-ppl/exams/stage-01")).GetProperty("sittings").EnumerateArray());
    }
}
