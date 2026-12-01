using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>
/// The school reads the course catalog and takes courses from it. The catalog here is a handler that answers in place of the network,
/// so every way another machine can be wrong is tried: down, damaged, too new, sending the school elsewhere, sending another file.
/// </summary>
public sealed class CatalogTests : IDisposable
{
    private const string Address = "https://catalog.example/catalog/";
    private const string Sky = "sky";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-catalog-" + Guid.NewGuid().ToString("N"));
    private readonly FakeCatalog _catalog = new();
    private readonly Clock _clock = new();

    private string Main => Path.Combine(_root, "courses");

    private string Extra => Path.Combine(_root, "more-courses");

    public void Dispose()
    {
        _catalog.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>A clock the test moves.</summary>
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    /// <summary>The catalog's host as the school's requests see it: files by their path, every request noted.</summary>
    private sealed class FakeCatalog : HttpMessageHandler
    {
        public Dictionary<string, Func<HttpResponseMessage>> Files { get; } = [];

        public List<string> Asked { get; } = [];

        public bool Down { get; set; }

        public int Count(string ending) => Asked.Count(address => address.EndsWith(ending, StringComparison.Ordinal));

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            lock (Asked) Asked.Add(request.RequestUri!.AbsoluteUri);
            if (Down) throw new HttpRequestException(HttpRequestError.ConnectionError, "Connection refused");
            if (request.RequestUri.Host != "catalog.example") throw new HttpRequestException(HttpRequestError.NameResolutionError, "No such host");
            return Task.FromResult(Files.TryGetValue(request.RequestUri.AbsolutePath, out var file) ? file() : new HttpResponseMessage(HttpStatusCode.NotFound));
        }
    }

    /// <summary>A body that does not say how long it is, as a server that streams does not.</summary>
    private sealed class Unsized(byte[] bytes) : HttpContent
    {
        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => stream.WriteAsync(bytes).AsTask();

        protected override bool TryComputeLength(out long length)
        {
            length = 0;
            return false;
        }
    }

    private static HttpResponseMessage Bytes(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };

    /// <summary>C172 PPL: Extreme conditions, a course every school of these tests has: the one a catalog has something newer of.</summary>
    private const string There = TestSchool.ExtremeCourseId;

    /// <summary>The version of it the school has.</summary>
    private static readonly int Has = TestSchool.Extreme.Manifest.Version;

    /// <summary>Extreme conditions under another id and version, as the archive a catalog holds.</summary>
    private byte[] Archive(string id = Sky, int version = 1)
    {
        var folder = TestCourses.Copy(TestSchool.Extreme, Path.Combine(_root, Guid.NewGuid().ToString("N")), id, version);
        using var stream = new MemoryStream();
        ZipFile.CreateFromDirectory(folder, stream, CompressionLevel.Fastest, includeBaseDirectory: true);
        return stream.ToArray();
    }

    private static readonly DateTimeOffset SkyUpdated = new(2026, 11, 23, 9, 30, 0, TimeSpan.Zero);

    private static CatalogEntry Entry(string id, int version, byte[] archive, bool official = false, int format = 1, string? url = null, string? title = null) =>
        new(id, version, format, title ?? $"Course {id}", $"About {id}.", "A test", "C172", 2, 10, official, url ?? $"{id}-{version}.zip", archive.Length,
            Convert.ToHexStringLower(SHA256.HashData(archive)), new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.Zero));

    /// <summary>Publishes: the index lists these entries, and each archive given is served under its entry's plain name.</summary>
    private void Publish(params (CatalogEntry Entry, byte[]? Archive)[] courses)
    {
        using var index = new MemoryStream();
        new CatalogIndex(CatalogIndex.Current, [.. courses.Select(c => c.Entry)]).Write(index);
        var json = index.ToArray();
        _catalog.Files["/catalog/index.json"] = () => Bytes(json);
        foreach (var (entry, archive) in courses)
            if (archive is not null) _catalog.Files[$"/catalog/{entry.Id}-{entry.Version}.zip"] = () => Bytes(archive);
    }

    /// <summary>A voice as the archive a catalog holds: files by their names, whatever they are.</summary>
    private static byte[] VoiceZip(params (string Name, byte[] Bytes)[] files)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, bytes) in files)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(bytes);
            }
        }

        return stream.ToArray();
    }

    private static byte[] Mp3(string said) => [0xFF, 0xFB, 0x90, 0x00, .. Encoding.UTF8.GetBytes(said)];

    [Fact]
    public async Task A_voice_the_course_has_only_a_sample_of_is_heard_downloaded_from_the_catalog_chosen_and_removed_again()
    {
        // Extreme conditions as a download carries it: its default voice whole, and of "uk" one line as a sample.
        var course = Path.Combine(TestSchool.CopyOfCourses(Main), There);
        // It is the school's only course: a voice another course has would count as here too, its lines being shared.
        foreach (var other in Directory.GetDirectories(Main).Where(folder => Path.GetFileName(folder) != There)) Directory.Delete(other, true);
        var lines = CourseLines.Names(TestSchool.Extreme, EngineLines.All).Order(StringComparer.Ordinal).Take(2).ToArray();
        // A checkout has no audio: the default voice is given the two lines here.
        foreach (var line in lines) File.WriteAllBytes(Path.Combine(course, "voice", "us", line + ".mp3"), Mp3("us"));
        foreach (var other in Directory.GetDirectories(Path.Combine(course, "voice")).Where(folder => Path.GetFileName(folder) != "us")) Directory.Delete(other, true);
        var sample = Directory.CreateDirectory(Path.Combine(course, "voice-samples", "uk")).FullName;
        File.WriteAllBytes(Path.Combine(sample, lines[0] + ".mp3"), Mp3("the sample"));
        File.WriteAllText(Path.Combine(sample, "pack.json"), """{ "label": "British", "size": 4700000, "lines": 2 }""");

        var voice = VoiceZip(
            ("pack.json", """{ "label": "British" }"""u8.ToArray()),
            (lines[0] + ".mp3", Mp3("uk, the first line")),
            (lines[1] + ".mp3", Mp3("uk, the second line")),
            // None of these is a voice's: a line the course does not say, a file of another kind under a line's name, anything else, and a way out of the folder.
            (new string('A', 32) + ".mp3", Mp3("no line of the course")),
            (lines[1] + ".opus", Mp3("an mp3 under the name of an Opus file, long enough to be looked at whole")),
            ("setup.exe", [1, 2, 3]),
            ("../" + lines[0] + ".mp3", Mp3("outside")));
        var listed = new CatalogVoice("uk", "British", $"{There}-{Has}-voice-uk.zip", voice.Length, Convert.ToHexStringLower(SHA256.HashData(voice)), 2);
        void Offer(int version, CatalogVoice offered) => Publish((Entry(There, version, [1]) with { Voices = [offered], DefaultVoice = "us" }, null));
        Offer(Has, listed);
        _catalog.Files[$"/catalog/{listed.Url}"] = () => Bytes(voice);
        await using var school = await SchoolAsync();

        async Task<Dictionary<string, JsonElement>> VoicesAsync() =>
            (await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{There}/voices")).EnumerateArray().ToDictionary(v => v.GetProperty("id").GetString()!);
        var before = await VoicesAsync();
        Assert.Equal(["us", "uk", "piper"], before.Keys);
        Assert.Equal(("installed", true), (before["us"].GetProperty("state").GetString(), before["us"].GetProperty("default").GetBoolean()));
        Assert.Equal(("download", 4700000L, 2), (before["uk"].GetProperty("state").GetString(), before["uk"].GetProperty("size").GetInt64(), before["uk"].GetProperty("lines").GetInt32()));
        Assert.Equal("synthetic", before["piper"].GetProperty("state").GetString());
        // The list is the course's own: the catalog was not asked for it.
        Assert.Empty(_catalog.Asked);

        // Heard before it is had, and not yet a voice to choose.
        Assert.Equal(Mp3("the sample"), await school.Http.GetByteArrayAsync($"/api/courses/{There}/voices/uk/sample"));
        Assert.True((await school.Http.GetAsync($"/api/courses/{There}/voices/us/sample")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/courses/{There}/voices/nobody/sample")).StatusCode);
        Assert.DoesNotContain("uk", (await school.Http.GetFromJsonAsync<JsonElement>($"/api/speech/voices?course={There}")).EnumerateArray().Select(v => v.GetProperty("id").GetString()));

        var installed = await school.Http.PostAsync($"/api/catalog/{There}/voices/uk/install", null);
        Assert.Equal(HttpStatusCode.OK, installed.StatusCode);
        Assert.Equal(2, (await installed.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("lines").GetInt32());

        // Only the voice's own files arrived, and it is a voice now: chosen, it says its lines.
        Assert.Equal(new[] { lines[0] + ".mp3", lines[1] + ".mp3", "pack.json" }.Order(StringComparer.Ordinal), Names(Path.Combine(course, "voice", "uk")));
        Assert.False(File.Exists(Path.Combine(course, "voice", lines[0] + ".mp3")));
        var after = await VoicesAsync();
        Assert.Equal(("installed", true), (after["uk"].GetProperty("state").GetString(), after["uk"].GetProperty("removable").GetBoolean()));
        Assert.Equal(Mp3("uk, the first line"), File.ReadAllBytes(Path.Combine(course, "voice", "uk", lines[0] + ".mp3")));
        Assert.DoesNotContain(Directory.GetFileSystemEntries(school.DataDir), entry => Path.GetFileName(entry).StartsWith("voice-", StringComparison.Ordinal) || Path.GetFileName(entry).StartsWith("download-", StringComparison.Ordinal));

        // Removed, it is a sample again; the voice the course comes with is not removed here.
        Assert.Equal(HttpStatusCode.BadRequest, (await school.Http.DeleteAsync($"/api/courses/{There}/voices/us")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{There}/voices/uk")).StatusCode);
        Assert.False(Directory.Exists(Path.Combine(course, "voice", "uk")));
        Assert.Equal("download", (await VoicesAsync())["uk"].GetProperty("state").GetString());

        // A file that is not the one listed changes nothing; nor does a voice listed for another version, or one that is not listed.
        _catalog.Files[$"/catalog/{listed.Url}"] = () => Bytes([.. voice.AsSpan(0, voice.Length - 1), (byte)(voice[^1] ^ 1)]);
        var tampered = await school.Http.PostAsync($"/api/catalog/{There}/voices/uk/install", null);
        Assert.Equal(HttpStatusCode.BadRequest, tampered.StatusCode);
        Assert.Contains("checksum", await ErrorAsync(tampered), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(course, "voice", "uk")));
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PostAsync($"/api/catalog/{There}/voices/french/install", null)).StatusCode);

        Offer(Has + 1, listed);
        await school.Http.PostAsync("/api/catalog/refresh", null);
        var later = await school.Http.PostAsync($"/api/catalog/{There}/voices/uk/install", null);
        Assert.Equal(HttpStatusCode.BadRequest, later.StatusCode);
        Assert.Contains("another version", await ErrorAsync(later), StringComparison.Ordinal);
    }

    private Task<TestSchool> SchoolAsync(bool extra = false, string? address = Address) =>
        TestSchool.StartAsync(Directory.Exists(Main) ? Main : TestSchool.CopyOfCourses(Main), extra ? Extra : null, address, _catalog, _clock);

    private static async Task<JsonElement> CatalogAsync(TestSchool school) => await school.Http.GetFromJsonAsync<JsonElement>("/api/catalog");

    private static async Task<Dictionary<string, JsonElement>> OfferedAsync(TestSchool school) =>
        (await CatalogAsync(school)).GetProperty("courses").EnumerateArray().ToDictionary(c => c.GetProperty("id").GetString()!);

    private static Task<HttpResponseMessage> DownloadAsync(TestSchool school, string id) => school.Http.PostAsync($"/api/catalog/{id}/install", null);

    private static async Task<string> ErrorAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString()!;

    private static async Task<int?> InstalledVersionAsync(TestSchool school, string id) =>
        (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("courses").EnumerateArray()
            .Where(c => c.GetProperty("manifest").GetProperty("id").GetString() == id).Select(c => (int?)c.GetProperty("manifest").GetProperty("version").GetInt32()).FirstOrDefault();

    private static string[] Names(string folder) => Directory.Exists(folder) ? [.. Directory.GetFileSystemEntries(folder).Select(e => Path.GetFileName(e)!).Order(StringComparer.Ordinal)] : [];

    /// <summary>Nothing of a download is left: no file in the data folder, no working folder among the courses.</summary>
    private void AssertNothingLeft(TestSchool school)
    {
        Assert.DoesNotContain(Directory.Exists(school.DataDir) ? Directory.GetFiles(school.DataDir) : [], file => Path.GetFileName(file).StartsWith("download-", StringComparison.Ordinal));
        Assert.DoesNotContain(".incoming", Names(Main));
    }

    [Fact]
    public async Task Without_an_address_the_school_has_no_catalog_and_asks_nobody()
    {
        Publish((Entry(Sky, 1, Archive()), Archive()));
        await using var school = await SchoolAsync(address: "");

        var catalog = await CatalogAsync(school);

        Assert.Equal("off", catalog.GetProperty("state").GetString());
        Assert.Empty(catalog.GetProperty("courses").EnumerateArray());
        Assert.False(catalog.TryGetProperty("host", out _));
        Assert.Equal("off", (await (await school.Http.PostAsync("/api/catalog/refresh", null)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await DownloadAsync(school, Sky)).StatusCode);
        Assert.Empty(_catalog.Asked);
    }

    [Fact]
    public async Task Nothing_is_asked_of_the_catalog_until_the_page_asks_for_it()
    {
        Publish((Entry(Sky, 1, Archive()), Archive()));
        await using var school = await SchoolAsync();

        await school.Http.GetFromJsonAsync<JsonElement>("/api/courses");
        await school.Http.GetFromJsonAsync<JsonElement>("/api/student");
        await school.LiveAsync();

        Assert.Empty(_catalog.Asked);
    }

    [Fact]
    public async Task Each_course_of_the_catalog_says_what_the_school_has_of_it()
    {
        var own = TestSchool.Course.Manifest;
        var any = Archive();
        Publish(
            (Entry(Sky, 1, any), null), (Entry(Sky, 2, any, title: "Sky") with { PublishedAt = SkyUpdated }, null),
            // Finished once, unfinished in its latest version: neither listed nor downloaded.
            (Entry("wip", 1, any, title: "Wip"), null), (Entry("wip", 2, any, title: "Wip") with { Unfinished = true }, null),
            // Ours, in the version every school comes with: installed. A later one in a later format is only named.
            (Entry(TestSchool.CourseId, own.Version, any, official: true, title: own.Title), null), (Entry(TestSchool.CourseId, own.Version + 1, any, official: true, format: CourseFormat.Current + 1), null),
            // Extreme conditions: the school has one version, and the next is published.
            (Entry(There, Has + 1, any, title: "Test"), null),
            // Published only in a format this school does not read.
            (Entry("future", 4, any, format: CourseFormat.Current + 1, title: "Future"), null));
        await using var school = await SchoolAsync();

        var catalog = await CatalogAsync(school);

        Assert.Equal("ok", catalog.GetProperty("state").GetString());
        Assert.Equal("catalog.example", catalog.GetProperty("host").GetString());
        var courses = catalog.GetProperty("courses").EnumerateArray().ToList();
        // Ours first, then by title, then the ones that need a newer school.
        Assert.Equal([TestSchool.CourseId, Sky, There, "future"], courses.Select(c => c.GetProperty("id").GetString()));
        string State(int i) => courses[i].GetProperty("state").GetString()!;

        Assert.Equal("installed", State(0));
        Assert.True(courses[0].GetProperty("official").GetBoolean());
        Assert.Equal(own.Version, courses[0].GetProperty("version").GetInt32());
        Assert.Equal(own.Version, courses[0].GetProperty("installedVersion").GetInt32());
        Assert.Equal(own.Version + 1, courses[0].GetProperty("laterVersion").GetInt32());

        Assert.Equal("available", State(1));
        Assert.Equal(2, courses[1].GetProperty("version").GetInt32());
        Assert.Equal("Sky", courses[1].GetProperty("title").GetString());
        Assert.Equal(any.Length, courses[1].GetProperty("size").GetInt64());
        // The page sorts by when the version offered came out, and by when the course first did.
        Assert.Equal(SkyUpdated, courses[1].GetProperty("updatedAt").GetDateTimeOffset());
        Assert.Equal(new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.Zero), courses[1].GetProperty("addedAt").GetDateTimeOffset());
        Assert.False(courses[1].TryGetProperty("installedVersion", out _));
        Assert.False(courses[1].TryGetProperty("laterVersion", out _));
        // The page is told nothing it could download with: the address and the checksum stay with the server.
        Assert.False(courses[1].TryGetProperty("url", out _));
        Assert.False(courses[1].TryGetProperty("sha256", out _));

        Assert.Equal("update", State(2));
        Assert.Equal(Has, courses[2].GetProperty("installedVersion").GetInt32());

        Assert.Equal("newerSchool", State(3));
        Assert.Equal(4, courses[3].GetProperty("laterVersion").GetInt32());
        var refused = await DownloadAsync(school, "future");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Contains("newer school", await ErrorAsync(refused), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await DownloadAsync(school, "no-such-course")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await DownloadAsync(school, "wip")).StatusCode);
    }

    [Fact]
    public async Task A_course_is_downloaded_by_the_school_and_installed_and_then_shown_as_installed()
    {
        var archive = Archive();
        Publish((Entry(Sky, 1, archive), archive));
        await using var school = await SchoolAsync();
        var before = (await school.LiveAsync()).GetProperty("studentVersion").GetInt32();

        var response = await DownloadAsync(school, Sky);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("installed").GetBoolean());
        Assert.Equal(Sky, result.GetProperty("course").GetProperty("id").GetString());
        Assert.Equal(1, await InstalledVersionAsync(school, Sky));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId, Sky], Names(Main));
        Assert.True((await school.LiveAsync()).GetProperty("studentVersion").GetInt32() > before);
        Assert.Equal(["https://catalog.example/catalog/index.json", "https://catalog.example/catalog/sky-1.zip"], _catalog.Asked);
        AssertNothingLeft(school);
        Assert.Equal("installed", (await OfferedAsync(school))[Sky].GetProperty("state").GetString());

        // There is nothing newer, so a second press changes nothing and downloads nothing.
        var again = await DownloadAsync(school, Sky);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Contains("nothing newer", await ErrorAsync(again), StringComparison.Ordinal);
        Assert.Equal(1, _catalog.Count("sky-1.zip"));
    }

    [Fact]
    public async Task An_update_replaces_the_installed_course_and_keeps_the_old_folder_aside()
    {
        var first = Archive();
        var second = Archive(version: 2);
        Publish((Entry(Sky, 1, first), first));
        await using var school = await SchoolAsync();
        Assert.Equal(HttpStatusCode.OK, (await DownloadAsync(school, Sky)).StatusCode);

        // A new version is published; the school hears of it when it asks the catalog again.
        Publish((Entry(Sky, 1, first), first), (Entry(Sky, 2, second), second));
        Assert.Equal("installed", (await OfferedAsync(school))[Sky].GetProperty("state").GetString());
        Assert.Equal(HttpStatusCode.OK, (await school.Http.PostAsync("/api/catalog/refresh", null)).StatusCode);
        var offered = (await OfferedAsync(school))[Sky];
        Assert.Equal("update", offered.GetProperty("state").GetString());
        Assert.Equal(2, offered.GetProperty("version").GetInt32());

        Assert.Equal(HttpStatusCode.OK, (await DownloadAsync(school, Sky)).StatusCode);

        Assert.Equal(2, await InstalledVersionAsync(school, Sky));
        Assert.Equal("installed", (await OfferedAsync(school))[Sky].GetProperty("state").GetString());
        var kept = Assert.Single(Directory.GetDirectories(Path.Combine(Main, RemovedCourses.Folder)));
        Assert.EndsWith("-sky-v1", kept, StringComparison.Ordinal);
        Assert.Contains("\"version\": 1", File.ReadAllText(Path.Combine(kept, Sky, "manifest.json")), StringComparison.Ordinal);
        AssertNothingLeft(school);
    }

    [Fact]
    public async Task A_course_in_both_folders_is_offered_no_update_and_none_is_downloaded()
    {
        var newer = Archive(There, Has + 2);
        Publish((Entry(There, Has + 2, newer), newer));
        // A second copy of the course lies in the additional folder.
        using (var copy = new ZipArchive(new MemoryStream(Archive(There, Has + 1)))) copy.ExtractToDirectory(Extra);
        await using var school = await SchoolAsync(extra: true);

        Assert.Equal("twice", (await OfferedAsync(school))[There].GetProperty("state").GetString());
        var response = await DownloadAsync(school, There);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("installed twice", await ErrorAsync(response), StringComparison.Ordinal);
        Assert.Equal(0, _catalog.Count(".zip"));
        Assert.Equal(Has + 1, await InstalledVersionAsync(school, There));
    }

    [Fact]
    public async Task A_catalog_that_cannot_be_reached_is_a_quiet_note_and_the_school_runs_as_before()
    {
        _catalog.Down = true;
        await using var school = await SchoolAsync();

        var catalog = await CatalogAsync(school);

        Assert.Equal("unavailable", catalog.GetProperty("state").GetString());
        Assert.Contains("did not accept the connection", catalog.GetProperty("problem").GetString(), StringComparison.Ordinal);
        Assert.Empty(catalog.GetProperty("courses").EnumerateArray());
        Assert.Equal(4, (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("courses").GetArrayLength());
        var download = await DownloadAsync(school, Sky);
        Assert.Equal(HttpStatusCode.BadGateway, download.StatusCode);
        Assert.Contains("did not accept the connection", await ErrorAsync(download), StringComparison.Ordinal);
        // A catalog that is down is left alone for a minute, not asked on every visit.
        Assert.Equal(1, _catalog.Count("index.json"));

        // It comes back, and the school finds out once that minute is over.
        _catalog.Down = false;
        var archive = Archive();
        Publish((Entry(Sky, 1, archive), archive));
        Assert.Equal("unavailable", (await CatalogAsync(school)).GetProperty("state").GetString());
        _clock.Now += CatalogReader.FailureKeptFor;
        Assert.Equal("ok", (await CatalogAsync(school)).GetProperty("state").GetString());
        Assert.Equal(2, _catalog.Count("index.json"));
    }

    [Fact]
    public async Task The_index_is_kept_for_a_while_and_asked_for_again_when_the_student_says_so()
    {
        var archive = Archive();
        Publish((Entry(Sky, 1, archive), archive));
        await using var school = await SchoolAsync();

        await CatalogAsync(school);
        await CatalogAsync(school);
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => CatalogAsync(school)));
        Assert.Equal(1, _catalog.Count("index.json"));

        _clock.Now += CatalogReader.KeptFor - TimeSpan.FromSeconds(1);
        await CatalogAsync(school);
        Assert.Equal(1, _catalog.Count("index.json"));
        _clock.Now += TimeSpan.FromSeconds(1);
        await CatalogAsync(school);
        Assert.Equal(2, _catalog.Count("index.json"));

        Assert.Equal(HttpStatusCode.OK, (await school.Http.PostAsync("/api/catalog/refresh", null)).StatusCode);
        Assert.Equal(3, _catalog.Count("index.json"));
    }

    [Theory]
    [InlineData("{ not json", "can't be read")]
    [InlineData("{ \"format\": 99, \"courses\": [] }", "Update the school")]
    [InlineData("{ \"format\": 1, \"courses\": [ { \"id\": \"../up\", \"version\": 1 } ] }", "can't be")]
    [InlineData("<html><body>Welcome to our hotel's network</body></html>", "can't be read")]
    public async Task An_index_that_is_damaged_or_of_a_later_format_is_said_and_harms_nothing(string index, string says)
    {
        _catalog.Files["/catalog/index.json"] = () => Bytes(Encoding.UTF8.GetBytes(index));
        await using var school = await SchoolAsync();

        var catalog = await CatalogAsync(school);

        Assert.Equal("unavailable", catalog.GetProperty("state").GetString());
        Assert.Contains(says, catalog.GetProperty("problem").GetString(), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.OK, (await school.Http.GetAsync("/api/courses")).StatusCode);
        Assert.Equal(HttpStatusCode.BadGateway, (await DownloadAsync(school, Sky)).StatusCode);
    }

    [Fact]
    public async Task An_index_too_large_to_be_a_list_of_courses_and_an_answer_that_is_an_error_are_not_read()
    {
        _catalog.Files["/catalog/index.json"] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = new Unsized(new byte[CatalogHttp.MaxIndexBytes + 1]) };
        await using var school = await SchoolAsync();
        Assert.Contains("too large", (await CatalogAsync(school)).GetProperty("problem").GetString(), StringComparison.Ordinal);

        _catalog.Files["/catalog/index.json"] = () => new HttpResponseMessage(HttpStatusCode.InternalServerError);
        var failed = await (await school.Http.PostAsync("/api/catalog/refresh", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("(500)", failed.GetProperty("problem").GetString(), StringComparison.Ordinal);

        _catalog.Files["/catalog/index.json"] = () => new HttpResponseMessage(HttpStatusCode.MovedPermanently) { Headers = { Location = new Uri("https://elsewhere.example/index.json") } };
        var moved = await (await school.Http.PostAsync("/api/catalog/refresh", null)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("does not follow", moved.GetProperty("problem").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain(_catalog.Asked, address => address.Contains("elsewhere", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("https://elsewhere.example/sky-1.zip")]
    [InlineData("//elsewhere.example/sky-1.zip")]
    [InlineData("http://catalog.example/catalog/sky-1.zip")]
    [InlineData("https://catalog.example:8443/catalog/sky-1.zip")]
    [InlineData("https://catalog.example@elsewhere.example/sky-1.zip")]
    [InlineData("file:///etc/passwd")]
    public async Task An_archive_listed_at_another_address_than_the_catalogs_own_is_never_asked_for(string url)
    {
        var archive = Archive();
        Publish((Entry(Sky, 1, archive, url: url), archive));
        await using var school = await SchoolAsync();
        Assert.Equal("available", (await OfferedAsync(school))[Sky].GetProperty("state").GetString());

        var response = await DownloadAsync(school, Sky);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("not the catalog's own", await ErrorAsync(response), StringComparison.Ordinal);
        Assert.Equal(["https://catalog.example/catalog/index.json"], _catalog.Asked);
        Assert.Null(await InstalledVersionAsync(school, Sky));
    }

    [Fact]
    public async Task An_archive_elsewhere_on_the_catalogs_own_host_is_taken()
    {
        var archive = Archive();
        Publish((Entry(Sky, 1, archive, url: "../files/sky.zip"), null));
        _catalog.Files["/files/sky.zip"] = () => Bytes(archive);
        await using var school = await SchoolAsync();

        Assert.Equal(HttpStatusCode.OK, (await DownloadAsync(school, Sky)).StatusCode);
        Assert.Equal(1, await InstalledVersionAsync(school, Sky));
    }

    [Fact]
    public async Task A_download_that_is_sent_on_to_another_address_is_refused_and_not_followed()
    {
        var archive = Archive();
        Publish((Entry(Sky, 1, archive), null));
        _catalog.Files["/catalog/sky-1.zip"] = () => new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("https://elsewhere.example/sky-1.zip") } };
        await using var school = await SchoolAsync();

        var response = await DownloadAsync(school, Sky);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("does not follow", await ErrorAsync(response), StringComparison.Ordinal);
        Assert.DoesNotContain(_catalog.Asked, address => address.Contains("elsewhere", StringComparison.Ordinal));
        Assert.Null(await InstalledVersionAsync(school, Sky));
        AssertNothingLeft(school);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(1, false)]
    [InlineData(-1, true)]
    [InlineData(-1, false)]
    public async Task A_download_of_another_size_than_the_catalog_lists_is_stopped_and_leaves_nothing(int more, bool saysItsLength)
    {
        var archive = Archive();
        var sent = more > 0 ? [.. archive, .. new byte[200_000]] : archive[..^100];
        Publish((Entry(Sky, 1, archive), null));
        _catalog.Files["/catalog/sky-1.zip"] = () => new HttpResponseMessage(HttpStatusCode.OK) { Content = saysItsLength ? new ByteArrayContent(sent) : new Unsized(sent) };
        await using var school = await SchoolAsync();

        var response = await DownloadAsync(school, Sky);

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        Assert.Contains("Nothing was installed", await ErrorAsync(response), StringComparison.Ordinal);
        Assert.Null(await InstalledVersionAsync(school, Sky));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));
        AssertNothingLeft(school);
    }

    [Fact]
    public async Task A_download_that_is_not_the_file_the_catalog_listed_is_refused_by_its_checksum()
    {
        var archive = Archive();
        var tampered = (byte[])archive.Clone();
        tampered[^10] ^= 0xFF;
        Publish((Entry(Sky, 1, archive), null));
        _catalog.Files["/catalog/sky-1.zip"] = () => Bytes(tampered);
        await using var school = await SchoolAsync();

        var response = await DownloadAsync(school, Sky);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("checksum", await ErrorAsync(response), StringComparison.Ordinal);
        Assert.Null(await InstalledVersionAsync(school, Sky));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));
        AssertNothingLeft(school);
    }

    [Fact]
    public async Task An_archive_that_holds_another_course_than_the_one_listed_replaces_nothing()
    {
        // The catalog lists a newer Extreme conditions but its archive holds First Solo's id: pressing Update on one must never replace the other.
        var other = Archive(TestSchool.CourseId, 9);
        Publish((Entry(There, Has + 1, other), null));
        _catalog.Files[$"/catalog/{There}-{Has + 1}.zip"] = () => Bytes(other);
        await using var school = await SchoolAsync();

        var response = await DownloadAsync(school, There);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("which it was offered as", await ErrorAsync(response), StringComparison.Ordinal);
        Assert.Equal(TestSchool.Course.Manifest.Version, await InstalledVersionAsync(school, TestSchool.CourseId));
        Assert.Equal(Has, await InstalledVersionAsync(school, There));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));
    }

    [Fact]
    public async Task Nothing_is_downloaded_while_an_exercise_is_recorded_or_for_another_web_site()
    {
        var archive = Archive();
        Publish((Entry(Sky, 1, archive), archive));
        await using var school = await SchoolAsync();
        using var foreign = new HttpRequestMessage(HttpMethod.Post, $"/api/catalog/{Sky}/install");
        foreign.Headers.Add("Origin", "https://elsewhere.example");
        using var refresh = new HttpRequestMessage(HttpMethod.Post, "/api/catalog/refresh");
        refresh.Headers.Add("Origin", "https://elsewhere.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await school.Http.SendAsync(foreign)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await school.Http.SendAsync(refresh)).StatusCode);
        Assert.Empty(_catalog.Asked);

        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(0, 2));
        var id = await school.StartAsync("straight-level");

        var response = await DownloadAsync(school, Sky);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("End the exercise in progress", await ErrorAsync(response), StringComparison.Ordinal);
        Assert.Equal(0, _catalog.Count(".zip"));

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await DownloadAsync(school, Sky)).StatusCode);
    }

    [Theory]
    [InlineData("https://positiverate.typingrealm.org/catalog/", "https://positiverate.typingrealm.org/catalog/index.json")]
    [InlineData("https://positiverate.typingrealm.org/catalog", "https://positiverate.typingrealm.org/catalog/index.json")]
    [InlineData(" https://positiverate.typingrealm.org ", "https://positiverate.typingrealm.org/index.json")]
    [InlineData("http://localhost:8123/", "http://localhost:8123/index.json")]
    [InlineData("http://127.0.0.1:8123/catalog/", "http://127.0.0.1:8123/catalog/index.json")]
    public void The_address_is_a_folder_and_plain_http_is_taken_only_on_this_computer(string address, string index)
    {
        var catalog = new CatalogAddress(address);

        Assert.True(catalog.IsSet);
        Assert.Null(catalog.Problem);
        Assert.Equal(index, catalog.Index!.AbsoluteUri);
    }

    [Theory]
    [InlineData("http://positiverate.typingrealm.org/catalog/", "https")]
    [InlineData("http://192.168.1.20:8123/", "https")]
    [InlineData("ftp://positiverate.typingrealm.org/", "not a web address")]
    [InlineData("the catalog", "not a web address")]
    [InlineData("https://someone:secret@positiverate.typingrealm.org/", "not a web address")]
    public async Task An_address_that_cannot_be_used_is_said_and_never_asked(string address, string says)
    {
        var catalog = new CatalogAddress(address);
        Assert.True(catalog.IsSet);
        Assert.Null(catalog.Index);
        Assert.Contains(says, catalog.Problem, StringComparison.Ordinal);

        await using var school = await SchoolAsync(address: address);
        var read = await CatalogAsync(school);
        Assert.Equal("unavailable", read.GetProperty("state").GetString());
        Assert.Contains(says, read.GetProperty("problem").GetString(), StringComparison.Ordinal);
        Assert.Empty(_catalog.Asked);
    }

    [Fact]
    public void Without_an_address_there_is_no_catalog()
    {
        Assert.False(new CatalogAddress("").IsSet);
        Assert.False(new CatalogAddress("  ").IsSet);
        Assert.False(new CatalogAddress((string?)null).IsSet);
    }
}
