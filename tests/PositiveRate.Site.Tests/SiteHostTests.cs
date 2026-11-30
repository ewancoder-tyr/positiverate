using System.Net;
using System.Net.Http.Json;
using Xunit;

namespace PositiveRate.Site.Tests;

public class SiteHostTests
{
    private const string Index = """{"format":1,"courses":[]}""";

    private static readonly (string, string)[] Files =
    [
        ("web/index.html", "front page"),
        ("web/index.csr.html", "shell"),
        ("web/main-AB12CD34.js", "script"),
        ("web/favicon.ico", "icon"),
        ("catalog/index.json", Index),
        ("catalog/some-course-1.zip", "archive"),
        ("catalog/.voice-cache/line.mp3", "audio"),
        ("catalog/.work", "lock"),
    ];

    [Fact]
    public async Task Health_says_ok_and_a_version_and_is_never_kept()
    {
        await using var site = await TestSite.StartAsync(Files);

        var response = await site.Http.GetAsync("/api/health");
        var health = await response.Content.ReadFromJsonAsync<Health>();

        Assert.Equal("ok", health!.Status);
        Assert.False(string.IsNullOrWhiteSpace(health.Version));
        Assert.Equal(CacheHeaders.Never, response.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task The_front_page_is_asked_about_every_time_and_a_hashed_file_is_kept_for_good()
    {
        await using var site = await TestSite.StartAsync(Files);

        var page = await site.Http.GetAsync("/");
        var script = await site.Http.GetAsync("/main-AB12CD34.js");
        var icon = await site.Http.GetAsync("/favicon.ico");

        Assert.Equal("front page", await page.Content.ReadAsStringAsync());
        Assert.Equal(CacheHeaders.Revalidate, page.Headers.CacheControl!.ToString());
        Assert.Equal(CacheHeaders.Forever, script.Headers.CacheControl!.ToString());
        Assert.Equal(CacheHeaders.Revalidate, icon.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task An_address_the_site_does_not_have_gets_the_missing_page_with_404()
    {
        await using var site = await TestSite.StartAsync([.. Files, ("web/not-found/index.html", "no such page"), ("web/features/index.html", "features")]);

        var missing = await site.Http.GetAsync("/courses/anything");
        var page = await site.Http.GetAsync("/features/");

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal("no such page", await missing.Content.ReadAsStringAsync());
        Assert.Equal("text/html", missing.Content.Headers.ContentType!.MediaType);
        Assert.Equal(CacheHeaders.Revalidate, missing.Headers.CacheControl!.ToString());
        Assert.Equal("features", await page.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_page_asked_for_without_its_last_slash_is_sent_to_the_address_with_it()
    {
        await using var site = await TestSite.StartAsync([.. Files, ("web/features/index.html", "features")]);

        Assert.Equal("features", await site.Http.GetStringAsync("/features"));

        // The new address names no scheme and no host: the reverse proxy in front speaks https, the host behind it http.
        using var plain = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = site.Http.BaseAddress };
        var moved = await plain.GetAsync("/features?from=test");
        Assert.Equal(HttpStatusCode.MovedPermanently, moved.StatusCode);
        Assert.Equal("/features/?from=test", moved.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task Without_a_missing_page_an_address_that_is_no_file_gets_the_page_drawn_in_the_browser()
    {
        await using var site = await TestSite.StartAsync(Files);

        var response = await site.Http.GetAsync("/courses/anything");

        Assert.Equal("shell", await response.Content.ReadAsStringAsync());
        Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(CacheHeaders.Revalidate, response.Headers.CacheControl!.ToString());
    }

    [Fact]
    public async Task Without_a_page_for_unknown_addresses_the_front_page_answers()
    {
        await using var site = await TestSite.StartAsync(("web/index.html", "front page"));

        Assert.Equal("front page", await site.Http.GetStringAsync("/courses/anything"));
    }

    [Theory]
    [InlineData("/missing.js")]
    [InlineData("/api/nothing")]
    [InlineData("/api")]
    [InlineData("/catalog/missing.zip")]
    [InlineData("/catalog/nothing")]
    [InlineData("/catalog")]
    public async Task What_is_missing_is_missing_and_not_a_page(string address)
    {
        await using var site = await TestSite.StartAsync(Files);

        Assert.Equal(HttpStatusCode.NotFound, (await site.Http.GetAsync(address)).StatusCode);
    }

    [Fact]
    public async Task Only_reading_gets_the_websites_page()
    {
        await using var site = await TestSite.StartAsync(Files);

        var response = await site.Http.PostAsync("/courses/anything", null);

        Assert.False(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task The_catalogs_index_is_asked_about_every_time_and_an_archive_is_kept_for_a_while()
    {
        await using var site = await TestSite.StartAsync(Files);

        var index = await site.Http.GetAsync("/catalog/index.json");
        var archive = await site.Http.GetAsync("/catalog/some-course-1.zip");

        Assert.Equal(Index, await index.Content.ReadAsStringAsync());
        Assert.Equal("application/json", index.Content.Headers.ContentType!.MediaType);
        Assert.Equal(CacheHeaders.Revalidate, index.Headers.CacheControl!.ToString());
        Assert.Equal("archive", await archive.Content.ReadAsStringAsync());
        Assert.Equal(CacheHeaders.Archive, archive.Headers.CacheControl!.ToString());
    }

    [Theory]
    [InlineData("/catalog/.work")]
    [InlineData("/catalog/.voice-cache/line.mp3")]
    [InlineData("/catalog/%2Evoice-cache/line.mp3")]
    [InlineData("/catalog/%2ework")]
    public async Task A_name_that_starts_with_a_dot_is_never_served(string address)
    {
        await using var site = await TestSite.StartAsync(Files);

        Assert.Equal(HttpStatusCode.NotFound, (await site.Http.GetAsync(address)).StatusCode);
    }

    [Fact]
    public async Task A_download_is_sent_as_what_it_is_and_kept_for_a_while_and_the_checksums_are_asked_about_every_time()
    {
        await using var site = await TestSite.StartAsync(
            ("downloads/positiverate-0.1.0-beta-linux-x64.AppImage", "image"), ("downloads/positiverate-0.1.0-beta-win-x64.zip", "zip"), ("downloads/SHA256SUMS", "sums"), ("downloads/.partial", "half"));

        var image = await site.Http.GetAsync("/downloads/positiverate-0.1.0-beta-linux-x64.AppImage");
        Assert.Equal("image", await image.Content.ReadAsStringAsync());
        Assert.Equal("application/vnd.appimage", image.Content.Headers.ContentType!.MediaType);
        Assert.Equal(CacheHeaders.Archive, image.Headers.CacheControl!.ToString());
        Assert.Equal("application/x-zip-compressed", (await site.Http.GetAsync("/downloads/positiverate-0.1.0-beta-win-x64.zip")).Content.Headers.ContentType!.MediaType);
        var sums = await site.Http.GetAsync("/downloads/SHA256SUMS");
        Assert.Equal("text/plain", sums.Content.Headers.ContentType!.MediaType);
        Assert.Equal(CacheHeaders.Revalidate, sums.Headers.CacheControl!.ToString());
        Assert.Equal(HttpStatusCode.NotFound, (await site.Http.GetAsync("/downloads/.partial")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await site.Http.GetAsync("/downloads/positiverate-0.0.1-linux-x64.AppImage")).StatusCode);
    }

    [Fact]
    public async Task A_catalog_filled_after_the_start_is_served()
    {
        await using var site = await TestSite.StartAsync(("web/index.html", "front page"));
        Assert.Equal(HttpStatusCode.NotFound, (await site.Http.GetAsync("/catalog/index.json")).StatusCode);

        await File.WriteAllTextAsync(Path.Combine(site.Folder, "catalog", "index.json"), Index);

        Assert.Equal(Index, await site.Http.GetStringAsync("/catalog/index.json"));
    }

    [Fact]
    public async Task Without_a_built_website_the_api_and_the_catalog_still_answer()
    {
        await using var site = await TestSite.StartAsync(("catalog/index.json", Index));

        Assert.Equal(HttpStatusCode.OK, (await site.Http.GetAsync("/api/health")).StatusCode);
        Assert.Equal(Index, await site.Http.GetStringAsync("/catalog/index.json"));
        Assert.Equal(HttpStatusCode.NotFound, (await site.Http.GetAsync("/")).StatusCode);
    }
}
