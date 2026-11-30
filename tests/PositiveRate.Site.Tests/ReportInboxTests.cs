using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace PositiveRate.Site.Tests;

/// <summary>The inbox for problem reports: what it keeps, what it refuses, and that it gives nothing back.</summary>
public class ReportInboxTests
{
    [Fact]
    public async Task A_report_is_kept_under_a_name_made_here_and_never_served()
    {
        await using var site = await TestSite.StartAsync();

        var response = await SendAsync(site, Report("The score was said twice."));
        var kept = await response.Content.ReadFromJsonAsync<ReportKept>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var file = Assert.Single(Directory.GetFiles(Path.Combine(site.Folder, "reports")));
        Assert.Equal(kept!.Id + ".zip", Path.GetFileName(file));
        Assert.Equal(HttpStatusCode.NotFound, (await site.Http.GetAsync("/api/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await site.Http.GetAsync($"/api/reports/{kept.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await site.Http.GetAsync($"/reports/{kept.Id}.zip")).StatusCode);
    }

    [Fact]
    public async Task What_is_not_a_schools_report_is_refused_and_nothing_of_it_stays()
    {
        await using var site = await TestSite.StartAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(site, "not a zip"u8.ToArray())).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(site, Zip(("other.txt", "x")))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(site, Zip(("report.json", "[1]")))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(site, Zip(("report.json", "{")))).StatusCode);

        Assert.Empty(Directory.GetFiles(Path.Combine(site.Folder, "reports")));
    }

    [Fact]
    public async Task A_report_larger_than_one_may_be_is_refused_whether_or_not_its_length_is_said()
    {
        await using var site = await TestSite.StartAsync(new Dictionary<string, string?> { ["Site:ReportMaxBytes"] = "2000" }, null);
        var large = Report(string.Concat(Enumerable.Range(0, 2000).Select(i => Guid.NewGuid().ToString())));

        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await SendAsync(site, large)).StatusCode);
        using var unsized = new HttpRequestMessage(HttpMethod.Post, "/api/reports") { Content = new StreamContent(new MemoryStream(large)) };
        unsized.Headers.TransferEncodingChunked = true;
        Assert.Equal(HttpStatusCode.RequestEntityTooLarge, (await site.Http.SendAsync(unsized)).StatusCode);

        Assert.Empty(Directory.GetFiles(Path.Combine(site.Folder, "reports")));
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(site, Report("small"))).StatusCode);
    }

    [Fact]
    public async Task One_address_sends_only_so_many_an_hour_and_another_is_not_held_up_by_it()
    {
        await using var site = await TestSite.StartAsync(new Dictionary<string, string?> { ["Site:ReportsPerHour"] = "2" }, null);

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(site, Report("one"), "203.0.113.5")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(site, "junk"u8.ToArray(), "203.0.113.5")).StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendAsync(site, Report("three"), "203.0.113.5")).StatusCode);
        // What the caller wrote before the proxy's own entry is not believed.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await SendAsync(site, Report("three"), "198.51.100.1, 203.0.113.5")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(site, Report("another"), "203.0.113.9")).StatusCode);
    }

    [Fact]
    public async Task A_full_inbox_takes_nothing_more_and_the_site_goes_on()
    {
        var first = Report("one");
        await using var site = await TestSite.StartAsync(
            new Dictionary<string, string?> { ["Site:ReportMaxBytes"] = "1000", ["Site:ReportsMaxBytes"] = (1000 + first.Length).ToString(System.Globalization.CultureInfo.InvariantCulture) }, null);

        Assert.Equal(HttpStatusCode.OK, (await SendAsync(site, first)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(site, Report("two"))).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await SendAsync(site, Report("three"))).StatusCode);
        Assert.Equal(2, Directory.GetFiles(Path.Combine(site.Folder, "reports")).Length);
        Assert.Equal(HttpStatusCode.OK, (await site.Http.GetAsync("/api/health")).StatusCode);
    }

    private static async Task<HttpResponseMessage> SendAsync(TestSite site, byte[] body, string? forwardedFor = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/reports") { Content = new ByteArrayContent(body) };
        if (forwardedFor is not null) request.Headers.Add("X-Forwarded-For", forwardedFor);
        return await site.Http.SendAsync(request);
    }

    private static byte[] Report(string description) =>
        Zip(("report.json", System.Text.Json.JsonSerializer.Serialize(new { format = 1, description })), ("description.txt", description));

    private static byte[] Zip(params (string Name, string Content)[] entries)
    {
        var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content) in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(name).Open());
                writer.Write(content);
            }
        }

        return bytes.ToArray();
    }
}
