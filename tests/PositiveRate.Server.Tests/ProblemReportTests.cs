using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>A problem as one file: what it holds, what it leaves out, and that another school opens it as its data folder.</summary>
public sealed class ProblemReportTests
{
    [Fact]
    public async Task A_report_of_a_finished_recording_opens_in_another_school_and_grades_again()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        // Far more flown before the recording than a report keeps.
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 200));
        var id = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(300, 30));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).StatusCode);
        await school.FlyAsync(socket, TestSchool.LevelFlight(330, 100));
        (await school.Http.PutAsJsonAsync("/api/student/preferences", new { pilotName = "Somebody Private" })).EnsureSuccessStatusCode();
        var before = await school.AttemptAsync(id);

        var choices = await school.Http.GetFromJsonAsync<JsonElement>("/api/reports");
        var offered = Assert.Single(choices.GetProperty("recordings").EnumerateArray());
        Assert.Equal(id, offered.GetProperty("id").GetString());
        Assert.False(offered.GetProperty("running").GetBoolean());
        Assert.False(choices.TryGetProperty("sendsTo", out _));

        var report = await ReportAsync(school, new { description = " The score was said twice. ", attemptId = id, page = $"/attempts/{id}" });
        var folder = Unpack(report);
        var about = JsonElement.Parse(File.ReadAllText(Path.Combine(folder, "report.json")));
        Assert.Equal("The score was said twice.", about.GetProperty("description").GetString());
        Assert.Equal(id, about.GetProperty("recordingId").GetString());
        Assert.Equal("straight-level", about.GetProperty("exerciseId").GetString());
        Assert.False(about.GetProperty("inProgress").GetBoolean());
        Assert.Contains(about.GetProperty("courses").EnumerateArray(), c => c.GetProperty("id").GetString() == TestSchool.CourseId);
        Assert.Equal("The score was said twice.", File.ReadAllText(Path.Combine(folder, "description.txt")));
        Assert.True(File.Exists(Path.Combine(folder, "courses", TestSchool.CourseId, "manifest.json")));
        Assert.DoesNotContain(Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories), f => f.EndsWith(".mp3", StringComparison.Ordinal) || f.EndsWith(".opus", StringComparison.Ordinal));
        Assert.DoesNotContain("Somebody Private", System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(folder, "school.db"))), StringComparison.Ordinal);

        var whole = new FileInfo(Directory.GetFiles(Path.Combine(school.DataDir, "telemetry")).Single()).Length;
        Assert.True(new FileInfo(Directory.GetFiles(Path.Combine(folder, "telemetry")).Single()).Length < whole / 2);

        await using var other = await TestSchool.StartAsync(coursesDir: Path.Combine(folder, "courses"), dataDir: folder);
        var after = await other.AttemptAsync(id);
        Assert.Equal(before.GetProperty("grade").GetRawText(), after.GetProperty("grade").GetRawText());
        Assert.True(after.GetProperty("telemetryKept").GetBoolean());
        Assert.Equal(before.GetProperty("samples").GetArrayLength(), after.GetProperty("samples").GetArrayLength());
        var regrade = await other.Http.PostAsync($"/api/attempts/{id}/regrade", null);
        Assert.True(regrade.StatusCode == HttpStatusCode.NoContent, await regrade.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_report_takes_the_recording_in_progress_as_it_stands_and_the_recording_goes_on()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var id = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 20));

        var choices = await school.Http.GetFromJsonAsync<JsonElement>("/api/reports");
        Assert.True(choices.GetProperty("recordings")[0].GetProperty("running").GetBoolean());

        var folder = Unpack(await ReportAsync(school, new { description = "No prompt after the first step.", attemptId = id }));
        Assert.True(JsonElement.Parse(File.ReadAllText(Path.Combine(folder, "report.json"))).GetProperty("inProgress").GetBoolean());
        Assert.True(File.Exists(Path.Combine(folder, "live.json")));
        Assert.Equal(id, (await school.LiveAsync()).GetProperty("attempt").GetProperty("id").GetString());
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).StatusCode);

        await using var other = await TestSchool.StartAsync(coursesDir: Path.Combine(folder, "courses"), dataDir: folder);
        var reported = await other.AttemptAsync(id);
        Assert.True(reported.GetProperty("samples").GetArrayLength() > 0);
        var regrade = await other.Http.PostAsync($"/api/attempts/{id}/regrade", null);
        Assert.True(regrade.StatusCode == HttpStatusCode.NoContent, await regrade.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_report_needs_only_a_description()
    {
        await using var school = await TestSchool.StartAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await school.Http.PostAsJsonAsync("/api/reports", new { description = "  " })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PostAsJsonAsync("/api/reports", new { description = "x", attemptId = "nothing" })).StatusCode);

        using var zip = new ZipArchive(new MemoryStream(await ReportAsync(school, new { description = "The Courses page is blank." })));
        Assert.Equal(["description.txt", "report.json"], zip.Entries.Select(e => e.FullName).Order());
        await NoWorkLeftAsync(school);
    }

    [Fact]
    public async Task A_report_is_sent_only_where_the_settings_say_and_a_refusal_is_said_plainly()
    {
        var inbox = new Inbox();
        await using var school = await TestSchool.StartAsync(settings: new Dictionary<string, string?> { ["Reports:Address"] = "https://reports.example/api/reports" }, reportsHandler: inbox);
        Assert.Equal("reports.example", (await school.Http.GetFromJsonAsync<JsonElement>("/api/reports")).GetProperty("sendsTo").GetString());

        var sent = await school.Http.PostAsJsonAsync("/api/reports/send", new { description = "The Courses page is blank." });
        Assert.Equal("kept-1", (await sent.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString());
        Assert.Equal(new Uri("https://reports.example/api/reports"), inbox.AskedAt);
        using (var zip = new ZipArchive(new MemoryStream(inbox.Body!)))
            Assert.Equal(["description.txt", "report.json"], zip.Entries.Select(e => e.FullName).Order());
        await NoWorkLeftAsync(school);

        inbox.Answer = HttpStatusCode.TooManyRequests;
        var refused = await school.Http.PostAsJsonAsync("/api/reports/send", new { description = "Again." });
        Assert.Equal(HttpStatusCode.BadGateway, refused.StatusCode);
        Assert.Contains("save the report as a file", (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("http://reports.example/api/reports")]
    [InlineData("not an address")]
    public async Task A_school_with_no_usable_address_sends_nothing(string? address)
    {
        var inbox = new Inbox();
        await using var school = await TestSchool.StartAsync(settings: new Dictionary<string, string?> { ["Reports:Address"] = address }, reportsHandler: inbox);

        Assert.False((await school.Http.GetFromJsonAsync<JsonElement>("/api/reports")).TryGetProperty("sendsTo", out _));
        Assert.Equal(HttpStatusCode.BadGateway, (await school.Http.PostAsJsonAsync("/api/reports/send", new { description = "x" })).StatusCode);
        Assert.Null(inbox.AskedAt);
    }

    /// <summary>Stands for the website's inbox.</summary>
    private sealed class Inbox : HttpMessageHandler
    {
        public HttpStatusCode Answer { get; set; } = HttpStatusCode.OK;
        public Uri? AskedAt { get; private set; }
        public byte[]? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            AskedAt = request.RequestUri;
            Body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            return new HttpResponseMessage(Answer) { Content = JsonContent.Create(new { id = "kept-1" }) };
        }
    }

    /// <summary>
    /// The report is streamed from a file that is deleted when the server closes it, which happens only after the last byte has
    /// gone out: the client can read the whole body a moment before that, so the check waits for it.
    /// </summary>
    private static async Task NoWorkLeftAsync(TestSchool school)
    {
        for (var i = 0; i < 100 && Directory.GetFileSystemEntries(school.DataDir, "report-*").Length > 0; i++) await Task.Delay(50);
        Assert.Empty(Directory.GetFileSystemEntries(school.DataDir, "report-*"));
    }

    private static async Task<byte[]> ReportAsync(TestSchool school, object request)
    {
        var response = await school.Http.PostAsJsonAsync("/api/reports", request);
        response.EnsureSuccessStatusCode();
        Assert.StartsWith("positiverate-report-", response.Content.Headers.ContentDisposition!.FileName!.Trim('"'), StringComparison.Ordinal);
        return await response.Content.ReadAsByteArrayAsync();
    }

    /// <summary>Into a folder the school started on it deletes.</summary>
    private static string Unpack(byte[] report)
    {
        var folder = Path.Combine(Path.GetTempPath(), "positiverate-tests-" + Guid.NewGuid().ToString("N"));
        using var zip = new ZipArchive(new MemoryStream(report));
        zip.ExtractToDirectory(folder);
        return folder;
    }
}
