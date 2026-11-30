using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>A student's data as one backup file and back: with the replays, without them, and what is kept aside.</summary>
public sealed class BackupTests
{
    [Fact]
    public void Every_table_of_the_schema_is_backed_up()
    {
        var dir = Path.Combine(Path.GetTempPath(), "positiverate-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var tables = new SqliteDatabase(dir).Tables();
            Assert.Equal(tables.Order(), SqliteBackupStore.Tables.Select(t => t.Table).Order());
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public async Task A_backup_without_replays_keeps_every_pass_grade_and_logbook_line_and_refuses_grading_again()
    {
        await using var school = await TestSchool.StartAsync();
        var id = await FlyAsync(school);
        var before = await school.AttemptAsync(id);
        var logbook = await school.Http.GetFromJsonAsync<JsonElement>("/api/logbook");
        await DoneAsync(school);

        var sizes = await school.Http.GetFromJsonAsync<JsonElement>("/api/backup");
        Assert.Equal(1, sizes.GetProperty("recordings").GetInt32());
        Assert.Equal(1, sizes.GetProperty("replayFlights").GetInt32());
        Assert.True(sizes.GetProperty("replayBytes").GetInt64() > 0);
        Assert.True(sizes.GetProperty("progressPackedBytes").GetInt64() < sizes.GetProperty("progressBytes").GetInt64());

        var backup = await school.Http.GetByteArrayAsync("/api/backup/file?replays=false");
        using (var zip = new ZipArchive(new MemoryStream(backup)))
            Assert.Equal(["positiverate-backup.json", "progress.db"], zip.Entries.Select(e => e.FullName).Order());

        await ClearAsync(school);
        var restored = await RestoreAsync(school, backup);
        Assert.Equal(1, restored.GetProperty("recordings").GetInt32());
        Assert.Equal(1, restored.GetProperty("flightsWithoutReplays").GetInt32());

        var after = await school.AttemptAsync(id);
        Assert.Equal(before.GetProperty("grade").GetRawText(), after.GetProperty("grade").GetRawText());
        Assert.Equal(before.GetProperty("summary").GetRawText(), after.GetProperty("summary").GetRawText());
        Assert.False(after.GetProperty("telemetryKept").GetBoolean());
        Assert.Empty(after.GetProperty("samples").EnumerateArray());

        var regrade = await school.Http.PostAsync($"/api/attempts/{id}/regrade", null);
        Assert.Equal(HttpStatusCode.Conflict, regrade.StatusCode);
        Assert.Equal(before.GetProperty("grade").GetRawText(), (await school.AttemptAsync(id)).GetProperty("grade").GetRawText());

        var logged = await school.Http.GetFromJsonAsync<JsonElement>("/api/logbook");
        Assert.Equal(logbook.GetProperty("entries").GetRawText(), logged.GetProperty("entries").GetRawText());
        var student = await school.Http.GetFromJsonAsync<JsonElement>("/api/student");
        Assert.NotEmpty(student.GetProperty("done").EnumerateObject());
    }

    [Fact]
    public async Task A_backup_with_replays_moves_to_another_school_whole()
    {
        await using var school = await TestSchool.StartAsync();
        var id = await FlyAsync(school);
        var before = await school.AttemptAsync(id);
        var backup = await school.Http.GetByteArrayAsync("/api/backup/file");

        await using var other = await TestSchool.StartAsync();
        var restored = await RestoreAsync(other, backup);
        Assert.Equal(0, restored.GetProperty("flightsWithoutReplays").GetInt32());

        var after = await other.AttemptAsync(id);
        Assert.True(after.GetProperty("telemetryKept").GetBoolean());
        Assert.Equal(before.GetProperty("samples").GetArrayLength(), after.GetProperty("samples").GetArrayLength());
        Assert.Equal(HttpStatusCode.NoContent, (await other.Http.PostAsync($"/api/attempts/{id}/regrade", null)).StatusCode);
        Assert.Equal(before.GetProperty("grade").GetRawText(), (await other.AttemptAsync(id)).GetProperty("grade").GetRawText());
    }

    [Fact]
    public async Task Grading_again_is_refused_when_a_flight_lost_its_telemetry_and_the_grade_stays()
    {
        await using var school = await TestSchool.StartAsync();
        var id = await FlyAsync(school);
        var before = await school.AttemptAsync(id);
        foreach (var file in Directory.GetFiles(Path.Combine(school.DataDir, "telemetry"))) File.Delete(file);

        var regrade = await school.Http.PostAsync($"/api/attempts/{id}/regrade", null);
        Assert.Equal(HttpStatusCode.Conflict, regrade.StatusCode);
        Assert.Contains("grade stays", (await regrade.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString(), StringComparison.Ordinal);
        Assert.Equal(before.GetProperty("grade").GetRawText(), (await school.AttemptAsync(id)).GetProperty("grade").GetRawText());
    }

    [Fact]
    public async Task What_a_restore_replaces_is_kept_aside_as_a_backup_that_restores_in_turn()
    {
        await using var school = await TestSchool.StartAsync();
        var empty = await school.Http.GetByteArrayAsync("/api/backup/file");
        var id = await FlyAsync(school);

        var restored = await RestoreAsync(school, empty);
        Assert.Equal(0, restored.GetProperty("recordings").GetInt32());
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/attempts/{id}")).StatusCode);
        Assert.Empty(Directory.GetFiles(Path.Combine(school.DataDir, "telemetry")));

        var aside = restored.GetProperty("keptAside").GetString()!;
        // A second restore in the same second keeps its own copy beside the first.
        var again = await RestoreAsync(school, empty);
        Assert.NotEqual(aside, again.GetProperty("keptAside").GetString());
        Assert.True(File.Exists(aside));
        var back = await RestoreAsync(school, await File.ReadAllBytesAsync(aside));
        Assert.Equal(1, back.GetProperty("recordings").GetInt32());
        var detail = await school.AttemptAsync(id);
        Assert.True(detail.GetProperty("telemetryKept").GetBoolean());
    }

    [Fact]
    public async Task A_file_that_is_not_a_backup_changes_nothing()
    {
        await using var school = await TestSchool.StartAsync();
        var id = await FlyAsync(school);

        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(school, "not a zip"u8.ToArray())).StatusCode);

        var other = new MemoryStream();
        using (var zip = new ZipArchive(other, ZipArchiveMode.Create, leaveOpen: true)) zip.CreateEntry("course.json");
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(school, other.ToArray())).StatusCode);

        var newer = new MemoryStream();
        using (var zip = new ZipArchive(newer, ZipArchiveMode.Create, leaveOpen: true))
        using (var writer = new StreamWriter(zip.CreateEntry("positiverate-backup.json").Open()))
            writer.Write("""{"format":99,"madeAt":"2026-11-23T10:00:00Z","replays":false,"recordings":0,"flights":0}""");
        var refused = await PostAsync(school, newer.ToArray());
        Assert.Contains("newer version", (await refused.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString(), StringComparison.Ordinal);

        Assert.Equal(HttpStatusCode.OK, (await school.Http.GetAsync($"/api/attempts/{id}")).StatusCode);
    }

    /// <summary>A finished recording of straight and level flight, on a flight that is then disconnected.</summary>
    private static async Task<string> FlyAsync(TestSchool school)
    {
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));
        var id = await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 30));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).StatusCode);
        socket.Abort();
        await TestSchool.UntilAsync(async () => !(await school.LiveAsync()).GetProperty("connected").GetBoolean());
        return id;
    }

    private static async Task DoneAsync(TestSchool school) =>
        (await school.Http.PutAsJsonAsync("/api/courses/positive-rate-ppl/lessons/straight-level", new { done = true })).EnsureSuccessStatusCode();

    private static async Task ClearAsync(TestSchool school) =>
        (await school.Http.PostAsJsonAsync("/api/data/clear", new { confirm = "DELETE" })).EnsureSuccessStatusCode();

    private static Task<HttpResponseMessage> PostAsync(TestSchool school, byte[] body)
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
        return school.Http.PostAsync("/api/backup", content);
    }

    private static async Task<JsonElement> RestoreAsync(TestSchool school, byte[] backup)
    {
        var response = await PostAsync(school, backup);
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {text}");
        return JsonSerializer.Deserialize<JsonElement>(text);
    }
}
