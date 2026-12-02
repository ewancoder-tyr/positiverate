using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>
/// A running school takes a course from an archive, replaces it, gives it as an archive, and lets it go, and keeps what the student flew in it.
/// Every course is the same in this, the school's own included, in the main folder or the additional one.
/// </summary>
public sealed class CourseInstallTests : IDisposable
{
    private const string Added = "added";
    private const string OwnLine = "Hold it level for thirty seconds, as the added course says.";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-install-" + Guid.NewGuid().ToString("N"));

    /// <summary>The school's main courses folder: a copy of the checkout's, since adding and removing write it.</summary>
    private string Main => Path.Combine(_root, "courses");

    /// <summary>The additional courses folder of a school started with one.</summary>
    private string Extra => Path.Combine(_root, "elsewhere", "more-courses");

    /// <summary>A school with our courses in its main folder, and the additional folder when asked for.</summary>
    private Task<TestSchool> SchoolAsync(bool extra = false) =>
        TestSchool.StartAsync(Directory.Exists(Main) ? Main : TestSchool.CopyOfCourses(Main), extra ? Extra : null);

    /// <summary>What lies in a courses folder, apart from the folder that removed and replaced courses are kept in, which has its own tests below.</summary>
    private static string[] Names(string folder) =>
        Directory.Exists(folder) ? [.. Directory.GetFileSystemEntries(folder).Select(e => Path.GetFileName(e)!).Where(name => name != RemovedCourses.Folder).Order(StringComparer.Ordinal)] : [];

    /// <summary>The folders kept aside in a courses folder, oldest first: each named by the time, the course, and its version.</summary>
    private static string[] KeptAside(string folder) =>
        Directory.Exists(Path.Combine(folder, RemovedCourses.Folder)) ? [.. Directory.GetDirectories(Path.Combine(folder, RemovedCourses.Folder)).Order(StringComparer.Ordinal)] : [];

    public void Dispose()
    {
        if (Directory.Exists(Main)) Lock(Main, false);
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>
    /// A school whose main folder it only reads, as in the AppImage: the folder is also made read-only on disk, so a write the school should never
    /// make fails the test. With an additional folder unless told otherwise, as the AppImage's launcher always sets one.
    /// </summary>
    private async Task<TestSchool> ReadOnlySchoolAsync(bool extra = true)
    {
        if (!Directory.Exists(Main)) TestSchool.CopyOfCourses(Main);
        Lock(Main, true);
        return await TestSchool.StartAsync(Main, extra ? Extra : null, settings: new Dictionary<string, string?> { ["Courses:DirReadOnly"] = "true" });
    }

    /// <summary>Takes away the right to write every folder under a folder, or gives it back.</summary>
    private static void Lock(string folder, bool locked)
    {
        if (OperatingSystem.IsWindows()) return;
        var mode = locked
            ? UnixFileMode.UserRead | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
            : UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute;
        foreach (var dir in Directory.GetDirectories(folder, "*", SearchOption.AllDirectories).Append(folder)) File.SetUnixFileMode(dir, mode);
    }

    private static async Task<JsonElement> ListAsync(TestSchool school) => await school.Http.GetFromJsonAsync<JsonElement>("/api/courses");

    /// <summary>C172 PPL: Extreme conditions, a course every school of these tests has: the one that is replaced, doubled, and removed.</summary>
    private const string There = TestSchool.ExtremeCourseId;

    /// <summary>The version of it the school has, and its title.</summary>
    private static readonly int Has = TestSchool.Extreme.Manifest.Version;
    private static readonly string ThereTitle = TestSchool.Extreme.Manifest.Title;

    /// <summary>A version above the one the school has, for a copy installed later.</summary>
    private static readonly int Newer = Has + 1;

    /// <summary>The lesson of the added course that the tests fly: First Solo's straight-and-level flight, and the version of its exercise.</summary>
    private const string Flown = "straight-level";
    private const string FlownFile = "exercises/straight-level.json";
    private static readonly int FlownVersion = TestSchool.Course.Find(Flown)!.SyllabusVersion;

    /// <summary>
    /// A course as a folder, with whatever the test changes. Under the id of Extreme conditions it is that course in another version. Under any
    /// other id it is First Solo as somebody's own course: another title, no place in our order, and its own line in the lesson flown.
    /// </summary>
    private string Course(string id = Added, int version = 1, Action<string>? more = null)
    {
        var into = Path.Combine(_root, Guid.NewGuid().ToString("N"));
        if (id == There)
        {
            var same = TestCourses.Copy(TestSchool.Extreme, into, id, version);
            more?.Invoke(same);
            return same;
        }

        var folder = TestCourses.Copy(TestSchool.Course, into, id, version);
        Change(folder, "manifest.json", $"\"title\": \"{TestSchool.Course.Manifest.Title}\"", "\"title\": \"Added course\"");
        Change(folder, "manifest.json", ",\n  \"order\": 10", "");
        const string Said = "Maintain straight and level for thirty seconds. Eyes outside, with only a glance at the instruments.";
        Change(folder, FlownFile, $"\"say\": \"{Said}\"", $"\"say\": \"{OwnLine}\"");
        more?.Invoke(folder);
        return folder;
    }

    private static void Change(string folder, string file, string from, string to) => TestCourses.Change(folder, file, from, to);

    /// <summary>A course folder as the archive a student is given: the folder, zipped.</summary>
    private static byte[] Archive(string folder)
    {
        using var stream = new MemoryStream();
        ZipFile.CreateFromDirectory(folder, stream, CompressionLevel.Fastest, includeBaseDirectory: true);
        return stream.ToArray();
    }

    private static async Task<HttpResponseMessage> InstallAsync(TestSchool school, byte[] archive, string? sha256 = null, bool replace = false)
    {
        using var body = new ByteArrayContent(archive);
        return await school.Http.PostAsync($"/api/courses?replace={(replace ? "true" : "false")}" + (sha256 is null ? "" : $"&sha256={sha256}"), body);
    }

    /// <summary>Installs an archive that must be taken, and gives the answer.</summary>
    private static async Task<JsonElement> InstalledAsync(TestSchool school, byte[] archive, bool replace = false)
    {
        var response = await InstallAsync(school, archive, replace: replace);
        Assert.True(response.StatusCode == HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.True(result.GetProperty("installed").GetBoolean());
        return result;
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString()!;

    private static async Task<Dictionary<string, JsonElement>> CoursesAsync(TestSchool school) =>
        (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("courses").EnumerateArray().ToDictionary(c => c.GetProperty("manifest").GetProperty("id").GetString()!);

    private static int Version(JsonElement course) => course.GetProperty("manifest").GetProperty("version").GetInt32();

    /// <summary>Flies the added course's level flight, the opening and the thirty seconds, to its end and gives the recording's id.</summary>
    private static async Task<string> FlyAddedAsync(TestSchool school)
    {
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(0, 2));
        var started = await school.Http.PostAsJsonAsync($"/api/courses/{Added}/exercises/{Flown}/attempts", new { });
        started.EnsureSuccessStatusCode();
        var id = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;
        await school.FlyAsync(socket, TestSchool.LevelFlight(2, 60));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).StatusCode);
        return id;
    }

    [Fact]
    public async Task A_course_is_installed_from_an_archive_taken_and_removed_without_a_restart()
    {
        await using var school = await SchoolAsync();
        var before = (await school.LiveAsync()).GetProperty("studentVersion").GetInt32();
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/speech?text={Uri.EscapeDataString(OwnLine)}&course={Added}&voice=us")).StatusCode);

        var folder = Course(more: course =>
        {
            Directory.CreateDirectory(Path.Combine(course, "voice", "us"));
            File.WriteAllText(Path.Combine(course, "voice", "us", LineAudio.FileName(OwnLine) + ".mp3"), "spoken");
        });
        var installed = await InstalledAsync(school, Archive(folder));

        Assert.Equal(Added, installed.GetProperty("course").GetProperty("id").GetString());
        var courses = await CoursesAsync(school);
        Assert.Equal([TestSchool.CourseId, TestSchool.NavigationCourseId, TestSchool.InstrumentCourseId, TestSchool.ExtremeCourseId, Added], courses.Keys);
        // With one courses folder, an added course lies beside the school's own, and is a course like them.
        Assert.Equal([Added, TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));
        Assert.All(courses.Values, course => Assert.Equal("main", course.GetProperty("place").GetString()));
        Assert.Equal(1, Version(courses[Added]));
        // Every device hears that the courses changed.
        Assert.True((await school.LiveAsync()).GetProperty("studentVersion").GetInt32() > before);

        // Its lessons are served, its line is spoken with the audio it brought, and it can be taken.
        Assert.Equal(Added, (await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{Added}/syllabus")).GetProperty("manifest").GetProperty("id").GetString());
        Assert.Equal("spoken", await school.Http.GetStringAsync($"/api/speech?text={Uri.EscapeDataString(OwnLine)}&course={Added}&voice=us"));
        var taken = await school.Http.PutAsJsonAsync("/api/student/preferences", new { activeCourse = Added });
        Assert.Equal(Added, (await taken.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("course").GetString());
        Assert.True((await school.Http.PutAsJsonAsync($"/api/courses/{Added}/lessons/{Flown}", new { done = true })).IsSuccessStatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{Added}")).StatusCode);

        Assert.Equal([TestSchool.CourseId, TestSchool.NavigationCourseId, TestSchool.InstrumentCourseId, TestSchool.ExtremeCourseId], (await CoursesAsync(school)).Keys);
        // The student was taking it: they are back in the first course, as when none was chosen.
        Assert.Equal(TestSchool.CourseId, (await school.Http.GetFromJsonAsync<JsonElement>("/api/student")).GetProperty("course").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/courses/{Added}/syllabus")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/speech?text={Uri.EscapeDataString(OwnLine)}&course={Added}&voice=us")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.DeleteAsync($"/api/courses/{Added}")).StatusCode);
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));

        // Installed again, the progress made in it is still there: it is kept by the course's id.
        await InstalledAsync(school, Archive(folder));
        Assert.Equal(1, (await CoursesAsync(school))[Added].GetProperty("done").GetInt32());
    }

    [Fact]
    public async Task A_course_that_is_already_there_is_replaced_only_when_that_is_said()
    {
        await using var school = await SchoolAsync();
        var newer = Archive(Course(There, version: 9));

        // Without the word, nothing changes, and the answer says what is there and what the archive holds.
        var asked = await InstallAsync(school, newer);
        Assert.Equal(HttpStatusCode.OK, asked.StatusCode);
        var answer = await asked.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(answer.GetProperty("installed").GetBoolean());
        Assert.Equal(9, answer.GetProperty("course").GetProperty("version").GetInt32());
        Assert.Equal(Has, answer.GetProperty("existing").GetProperty("version").GetInt32());
        Assert.Equal(ThereTitle, answer.GetProperty("existing").GetProperty("title").GetString());
        Assert.Equal("main", answer.GetProperty("existing").GetProperty("place").GetString());
        Assert.Equal(Has, Version((await CoursesAsync(school))[There]));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));

        // With it, the course the school came with is replaced like any other, and by a lower version too.
        await InstalledAsync(school, newer, replace: true);
        Assert.Equal(9, Version((await CoursesAsync(school))[There]));
        await InstalledAsync(school, Archive(Course(There, version: 3)), replace: true);
        Assert.Equal(3, Version((await CoursesAsync(school))[There]));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));

        // A folder the school could not read is asked about as well: it may be somebody's work with a slip in it.
        File.WriteAllText(Path.Combine(Main, There, "manifest.json"), "{ not json");
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/rescan", null)).StatusCode);
        var broken = await (await InstallAsync(school, newer)).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(broken.GetProperty("installed").GetBoolean());
        Assert.False(broken.GetProperty("existing").TryGetProperty("version", out _));
        await InstalledAsync(school, newer, replace: true);
        Assert.Empty((await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("refused").EnumerateArray());
    }

    [Fact]
    public async Task The_schools_own_course_is_exported_removed_and_added_back_from_its_export()
    {
        await using var school = await SchoolAsync();
        var export = await school.Http.GetAsync($"/api/courses/{TestSchool.CourseId}/archive");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("application/zip", export.Content.Headers.ContentType?.MediaType);
        Assert.Equal($"{TestSchool.CourseId}-{TestSchool.Course.Manifest.Version}.zip", export.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var archive = await export.Content.ReadAsByteArrayAsync();
        // Nothing of the export is left in the data folder once it is sent.
        Assert.DoesNotContain(Directory.GetFiles(school.DataDir), file => Path.GetFileName(file).StartsWith("export-", StringComparison.Ordinal));
        Assert.True((await school.Http.PutAsJsonAsync($"/api/courses/{TestSchool.CourseId}/lessons/navigraph-01", new { done = true })).IsSuccessStatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{TestSchool.CourseId}")).StatusCode);

        Assert.Equal([TestSchool.NavigationCourseId, TestSchool.InstrumentCourseId, TestSchool.ExtremeCourseId], (await CoursesAsync(school)).Keys);
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));
        // With the first of our courses gone, a student who chose none is in the next one listed.
        Assert.Equal(TestSchool.NavigationCourseId, (await school.Http.GetFromJsonAsync<JsonElement>("/api/student")).GetProperty("course").GetString());
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/courses/{TestSchool.CourseId}/archive")).StatusCode);

        await InstalledAsync(school, archive);

        var back = (await CoursesAsync(school))[TestSchool.CourseId];
        Assert.Equal(TestSchool.Course.Manifest.Version, Version(back));
        Assert.Equal(1, back.GetProperty("done").GetInt32());
        // The folder is the one that was exported, file for file.
        Assert.Equal(Files(Path.Combine(TestSchool.CoursesDir, TestSchool.CourseId)), Files(Path.Combine(Main, TestSchool.CourseId)));
    }

    /// <summary>Every file of a folder with its content's hash, by its path within the folder.</summary>
    private static List<string> Files(string folder) =>
        [.. Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => $"{Path.GetRelativePath(folder, file).Replace('\\', '/')} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))}")
            .Order(StringComparer.Ordinal)];

    [Fact]
    public async Task An_exported_course_is_the_same_course_on_another_school_without_what_the_system_left_in_its_folder()
    {
        string exported;
        var folder = Course(more: course =>
        {
            Directory.CreateDirectory(Path.Combine(course, "voice", "us"));
            File.WriteAllText(Path.Combine(course, "voice", "us", LineAudio.FileName(OwnLine) + ".mp3"), "spoken");
        });
        var archive = Path.Combine(_root, "exported.zip");
        await using (var first = await SchoolAsync())
        {
            await InstalledAsync(first, Archive(folder));
            // What a Mac and Windows leave in a folder that was looked at.
            exported = Path.Combine(Main, Added);
            File.WriteAllText(Path.Combine(exported, ".DS_Store"), "finder");
            File.WriteAllText(Path.Combine(exported, "lessons", "._straight-level.json"), "resource fork");
            File.WriteAllText(Path.Combine(exported, "exercises", "Thumbs.db"), "thumbnails");
            Assert.Equal(HttpStatusCode.NoContent, (await first.Http.PostAsync("/api/courses/rescan", null)).StatusCode);
            // The course is still read: a leftover is not a lesson.
            Assert.Contains(Added, (await CoursesAsync(first)).Keys);

            var export = await first.Http.GetAsync($"/api/courses/{Added}/archive");
            Assert.Equal($"{Added}-1.zip", export.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
            await File.WriteAllBytesAsync(archive, await export.Content.ReadAsByteArrayAsync());
        }

        using (var zip = ZipFile.OpenRead(archive))
        {
            Assert.All(zip.Entries, entry => Assert.StartsWith($"{Added}/", entry.FullName, StringComparison.Ordinal));
            Assert.DoesNotContain(zip.Entries, entry => entry.Name is ".DS_Store" or "Thumbs.db" || entry.Name.StartsWith("._", StringComparison.Ordinal));
        }

        var other = Path.Combine(_root, "other-school");
        Directory.CreateDirectory(other);
        await using var second = await TestSchool.StartAsync(other);
        await InstalledAsync(second, await File.ReadAllBytesAsync(archive));

        Assert.Equal([Added], (await CoursesAsync(second)).Keys);
        Assert.Equal(Files(folder), Files(Path.Combine(other, Added)));
        Assert.Equal("spoken", await second.Http.GetStringAsync($"/api/speech?text={Uri.EscapeDataString(OwnLine)}&course={Added}&voice=us"));
    }

    [Fact]
    public async Task The_last_course_can_be_removed_and_the_school_runs_with_none()
    {
        var only = Path.Combine(_root, "one-course");
        Directory.Move(Course(), Path.Combine(Directory.CreateDirectory(only).FullName, Added));
        await using var school = await TestSchool.StartAsync(only);
        var archive = await school.Http.GetByteArrayAsync($"/api/courses/{Added}/archive");
        Assert.True((await school.Http.PutAsJsonAsync("/api/student/preferences", new { activeCourse = Added })).IsSuccessStatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{Added}")).StatusCode);

        var courses = await school.Http.GetFromJsonAsync<JsonElement>("/api/courses");
        Assert.Empty(courses.GetProperty("courses").EnumerateArray());
        Assert.False(courses.TryGetProperty("active", out _));
        Assert.Empty(Names(only));
        // The student is in no course, and what does not need one still answers.
        var student = await school.Http.GetFromJsonAsync<JsonElement>("/api/student");
        Assert.False(student.TryGetProperty("course", out _));
        Assert.True((await school.Http.GetAsync("/api/live")).IsSuccessStatusCode);
        Assert.True((await school.Http.GetAsync("/api/logbook")).IsSuccessStatusCode);
        Assert.True((await school.Http.GetAsync("/api/engine")).IsSuccessStatusCode);
        Assert.True((await school.Http.GetAsync("/api/speech/lines")).IsSuccessStatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/courses/{Added}/syllabus")).StatusCode);

        // And it is added back, and taken again: the choice was kept.
        await InstalledAsync(school, archive);
        Assert.Equal(Added, (await school.Http.GetFromJsonAsync<JsonElement>("/api/student")).GetProperty("course").GetString());
    }

    [Fact]
    public async Task A_folder_put_among_the_courses_by_hand_is_found_by_reading_them_again()
    {
        await using var school = await SchoolAsync();
        var place = Path.Combine(Main, Added);
        Directory.Move(Course(), place);
        // A Mac's zip unpacked by hand with another tool leaves this beside the course.
        Directory.CreateDirectory(Path.Combine(Main, "__MACOSX", Added));
        Assert.DoesNotContain(Added, (await CoursesAsync(school)).Keys);

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/rescan", null)).StatusCode);
        Assert.Contains(Added, (await CoursesAsync(school)).Keys);
        Assert.Empty((await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("refused").EnumerateArray());

        Directory.Delete(place, true);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/rescan", null)).StatusCode);
        Assert.DoesNotContain(Added, (await CoursesAsync(school)).Keys);
    }

    [Fact]
    public async Task An_archive_that_is_wrong_is_refused_with_the_reason_and_leaves_nothing_behind()
    {
        await using var school = await SchoolAsync();
        var good = Archive(Course());

        async Task RefusedAsync(byte[] archive, string reason, string? sha256 = null)
        {
            var response = await InstallAsync(school, archive, sha256);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(reason, await ErrorAsync(response), StringComparison.Ordinal);
            Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));
            Assert.DoesNotContain(Added, (await CoursesAsync(school)).Keys);
        }

        await RefusedAsync(good, "checksum is different", sha256: new string('0', 64));
        await RefusedAsync("not a zip"u8.ToArray(), "isn't a zip archive");
        await RefusedAsync(good[..(good.Length / 2)], "isn't a zip archive");

        using (var stream = new MemoryStream())
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                using (var manifest = zip.CreateEntry("added/manifest.json").Open()) manifest.Write("{}"u8);
                using var evil = zip.CreateEntry("../evil.json").Open();
                evil.Write("{}"u8);
            }

            await RefusedAsync(stream.ToArray(), "leaves the course's folder");
            Assert.False(File.Exists(Path.Combine(_root, "evil.json")));
            Assert.False(File.Exists(Path.Combine(Main, "evil.json")));
        }

        await RefusedAsync(Archive(Course(more: course => File.Delete(Path.Combine(course, "course.json")))), "course.json is missing");
        await RefusedAsync(Archive(Course(more: course => Change(course, "manifest.json", "\"format\": 1", $"\"format\": {CourseFormat.Current + 1}"))), "Update the school");
        // The folder in the archive is the course's id, and the manifest must agree.
        await RefusedAsync(Archive(Course(more: course => Change(course, "manifest.json", $"\"id\": \"{Added}\"", "\"id\": \"other\""))), "must be the name of the course's folder");
        // A wrong archive of a course that is there never touches it, also when replacing was said.
        var wrong = await InstallAsync(school, Archive(Course(There, version: 9, more: course => File.Delete(Path.Combine(course, "course.json")))), replace: true);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Equal(Has, Version((await CoursesAsync(school))[There]));

        // With the checksum it really has, in either case of the letters, it is taken.
        var sha = Convert.ToHexString(SHA256.HashData(good));
        Assert.Equal(HttpStatusCode.OK, (await InstallAsync(school, good, sha.ToLowerInvariant())).StatusCode);
        Assert.Equal([Added, TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));
    }

    [Fact]
    public async Task A_removed_or_replaced_course_is_moved_aside_whole_and_can_be_put_back_by_hand()
    {
        await using var school = await SchoolAsync();
        // Something the student did to the course by hand, which is in no archive.
        var note = Path.Combine(Main, There, "voice", "my-own-recording.mp3");
        Directory.CreateDirectory(Path.GetDirectoryName(note)!);
        File.WriteAllText(note, "hours of work");

        // Replaced: the folder as it was is kept, with what was in it.
        await InstalledAsync(school, Archive(Course(There, Has + 1)), replace: true);
        var replaced = Assert.Single(KeptAside(Main));
        Assert.EndsWith($"-{There}-v{Has}", replaced, StringComparison.Ordinal);
        Assert.Equal([There], Names(replaced));
        Assert.Equal("hours of work", File.ReadAllText(Path.Combine(replaced, There, "voice", "my-own-recording.mp3")));
        Assert.False(File.Exists(note));

        // Removed: the same.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{There}")).StatusCode);
        Assert.Equal([TestSchool.CourseId, TestSchool.NavigationCourseId, TestSchool.InstrumentCourseId], (await CoursesAsync(school)).Keys);
        var kept = KeptAside(Main);
        Assert.Equal(2, kept.Length);
        Assert.EndsWith($"-{There}-v{Has + 1}", kept[1], StringComparison.Ordinal);
        // Nothing kept aside is taken for a course, or listed as one that could not be read.
        Assert.Empty((await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("refused").EnumerateArray());

        // Putting one back is moving its folder up again and having the school look.
        Directory.Move(Path.Combine(replaced, There), Path.Combine(Main, There));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/rescan", null)).StatusCode);
        Assert.Equal(Has, Version((await CoursesAsync(school))[There]));
        Assert.Equal("hours of work", File.ReadAllText(note));
    }

    [Fact]
    public async Task Only_the_last_few_removed_courses_are_kept_and_a_folder_the_school_could_not_read_is_kept_too()
    {
        await using var school = await SchoolAsync();
        for (var version = 1; version <= RemovedCourses.Kept + 2; version++)
        {
            await InstalledAsync(school, Archive(Course(version: version)));
            Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{Added}")).StatusCode);
        }

        var kept = KeptAside(Main);
        Assert.Equal(RemovedCourses.Kept, kept.Length);
        // The latest are the ones kept. Several in one second are told apart, and none is written over.
        Assert.Equal([3, 4, 5], kept.Select(folder => JsonElement.Parse(File.ReadAllText(Path.Combine(folder, Added, "manifest.json"))).GetProperty("version").GetInt32()).Order());

        // A folder with a manifest the school can't read has no version to be named by.
        var broken = Directory.CreateDirectory(Path.Combine(Main, "broken")).FullName;
        File.WriteAllText(Path.Combine(broken, "manifest.json"), "{ not a manifest");
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/rescan", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync("/api/courses/broken")).StatusCode);
        Assert.Contains(KeptAside(Main), folder => folder.EndsWith("-broken", StringComparison.Ordinal) && File.Exists(Path.Combine(folder, "broken", "manifest.json")));
        Assert.Equal(RemovedCourses.Kept, KeptAside(Main).Length);
    }

    [Fact]
    public void Letting_go_of_an_old_removed_course_never_follows_a_link_out_of_it()
    {
        if (OperatingSystem.IsWindows()) return;

        var outside = Directory.CreateDirectory(Path.Combine(_root, "outside")).FullName;
        File.WriteAllText(Path.Combine(outside, "thesis.txt"), "years of work");
        var at = new DateTimeOffset(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);
        // A course folder with a link in it is refused by the school, and can still be removed.
        var linked = Directory.CreateDirectory(Path.Combine(Main, "linked")).FullName;
        Directory.CreateSymbolicLink(Path.Combine(linked, "images"), outside);
        var first = RemovedCourses.Keep(linked, 1, at);
        Assert.True(Directory.Exists(Path.Combine(first, "images")));
        // Somebody put a link among the kept folders by hand.
        Directory.CreateSymbolicLink(Path.Combine(Main, RemovedCourses.Folder, "20260101-000000-by-hand"), outside);

        for (var i = 1; i <= RemovedCourses.Kept; i++)
            RemovedCourses.Keep(Directory.CreateDirectory(Path.Combine(Main, "plain")).FullName, i, at.AddMinutes(i));

        Assert.Equal(RemovedCourses.Kept, KeptAside(Main).Length);
        Assert.All(KeptAside(Main), folder => Assert.Contains("-plain-v", folder, StringComparison.Ordinal));
        Assert.Equal("years of work", File.ReadAllText(Path.Combine(outside, "thesis.txt")));

        // The folder itself being a link elsewhere is refused: nothing is moved there.
        var other = Directory.CreateDirectory(Path.Combine(_root, "other-courses")).FullName;
        Directory.CreateSymbolicLink(Path.Combine(other, RemovedCourses.Folder), outside);
        var course = Directory.CreateDirectory(Path.Combine(other, "plain")).FullName;
        Assert.Throws<IOException>(() => RemovedCourses.Keep(course, 1, at));
        Assert.True(Directory.Exists(course));
        Assert.Equal(["thesis.txt"], Names(outside));
    }

    [Fact]
    public async Task Only_a_course_folder_is_ever_removed()
    {
        await using var school = await SchoolAsync(extra: true);
        // The additional folder can be any folder: somebody's documents lie in it beside the courses.
        var documents = Directory.CreateDirectory(Path.Combine(Extra, "documents")).FullName;
        File.WriteAllText(Path.Combine(documents, "thesis.txt"), "years of work");
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/rescan", null)).StatusCode);
        var refused = Assert.Single((await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("refused").EnumerateArray());
        Assert.Equal("documents", refused.GetProperty("folder").GetString());
        Assert.Equal("extra", refused.GetProperty("place").GetString());

        var response = await school.Http.DeleteAsync("/api/courses/documents?place=extra");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("by hand", await ErrorAsync(response), StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(documents, "thesis.txt")));
        // Nothing but a plain folder name in one of the two places is looked for.
        foreach (var name in new[] { "..", ".incoming", "..%2Fcourses", "no-such-course", "__MACOSX" })
            Assert.Equal(HttpStatusCode.NotFound, (await school.Http.DeleteAsync($"/api/courses/{name}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.DeleteAsync($"/api/courses/{There}?place=elsewhere")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.DeleteAsync($"/api/courses/{There}?place=extra")).StatusCode);
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));
    }

    [Fact]
    public async Task A_request_from_another_web_site_installs_and_removes_nothing()
    {
        await using var school = await SchoolAsync();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/courses") { Content = new ByteArrayContent(Archive(Course())) };
        request.Headers.Add("Origin", "https://elsewhere.example");
        using var removal = new HttpRequestMessage(HttpMethod.Delete, $"/api/courses/{There}");
        removal.Headers.Add("Origin", "https://elsewhere.example");

        Assert.Equal(HttpStatusCode.Forbidden, (await school.Http.SendAsync(request)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await school.Http.SendAsync(removal)).StatusCode);
        Assert.Equal([TestSchool.CourseId, TestSchool.NavigationCourseId, TestSchool.InstrumentCourseId, TestSchool.ExtremeCourseId], (await CoursesAsync(school)).Keys);
    }

    [Fact]
    public async Task The_courses_are_not_changed_while_an_exercise_is_being_recorded()
    {
        await using var school = await SchoolAsync();
        await InstalledAsync(school, Archive(Course()));
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(0, 2));
        var id = await school.StartAsync("straight-level");

        var install = await InstallAsync(school, Archive(Course("another")));
        Assert.Equal(HttpStatusCode.Conflict, install.StatusCode);
        Assert.Contains("End the exercise in progress", await ErrorAsync(install), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.DeleteAsync($"/api/courses/{Added}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.DeleteAsync($"/api/courses/{TestSchool.CourseId}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.PostAsync("/api/courses/rescan", null)).StatusCode);
        Assert.Equal([TestSchool.CourseId, TestSchool.NavigationCourseId, TestSchool.InstrumentCourseId, TestSchool.ExtremeCourseId, Added], (await CoursesAsync(school)).Keys);
        // Exporting changes nothing, so it is allowed.
        Assert.Equal(HttpStatusCode.OK, (await school.Http.GetAsync($"/api/courses/{Added}/archive")).StatusCode);

        // Once it is ended, they are.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{Added}")).StatusCode);
    }

    [Fact]
    public async Task A_newer_version_replaces_the_course_whole_and_a_recording_keeps_the_grade_it_got()
    {
        await using var school = await SchoolAsync();
        var stale = Path.Combine("voice", "stale.mp3");
        await InstalledAsync(school, Archive(Course(more: course =>
        {
            Directory.CreateDirectory(Path.Combine(course, "voice"));
            File.WriteAllText(Path.Combine(course, stale), "old audio");
        })));
        Assert.True(File.Exists(Path.Combine(Main, Added, stale)));

        var id = await FlyAddedAsync(school);
        var flown = await school.AttemptAsync(id);
        Assert.True(flown.GetProperty("grade").GetProperty("passed").GetBoolean());
        Assert.Equal(FlownVersion, flown.GetProperty("grade").GetProperty("syllabusVersion").GetInt32());

        // Version 2 asks for a hold that the recording never flew, and no longer has the lesson's second exercise.
        await InstalledAsync(school, Archive(Course(version: 2, more: course =>
        {
            Change(course, FlownFile, $"\"syllabusVersion\": {FlownVersion}", $"\"syllabusVersion\": {FlownVersion + 1}");
            Change(course, FlownFile, "\"holdSeconds\": 30", "\"holdSeconds\": 300");
        })), replace: true);

        Assert.Equal(2, Version((await CoursesAsync(school))[Added]));
        Assert.False(File.Exists(Path.Combine(Main, Added, stale)));
        // The recording reads as it was graded, by the exercise of version 1, until the student has it graded again.
        var kept = await school.AttemptAsync(id);
        Assert.Equal(flown.GetProperty("grade").GetRawText(), kept.GetProperty("grade").GetRawText());
        var listed = Assert.Single((await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{Added}/exercises/{Flown}/attempts")).EnumerateArray());
        Assert.Equal(FlownVersion, listed.GetProperty("syllabusVersion").GetInt32());

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/attempts/{id}/regrade", null)).StatusCode);
        var regraded = await school.AttemptAsync(id);
        Assert.Equal(FlownVersion + 1, regraded.GetProperty("grade").GetProperty("syllabusVersion").GetInt32());
        Assert.False(regraded.GetProperty("grade").GetProperty("passed").GetBoolean());
    }

    [Fact]
    public async Task The_recordings_of_a_removed_course_stay_and_still_open()
    {
        await using var school = await SchoolAsync();
        await InstalledAsync(school, Archive(Course()));
        var id = await FlyAddedAsync(school);
        var flown = await school.AttemptAsync(id);
        var line = Assert.Single((await school.Http.GetFromJsonAsync<JsonElement>("/api/logbook")).GetProperty("entries").EnumerateArray());
        Assert.Equal("Straight-and-level flight", line.GetProperty("lesson").GetString());

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{Added}")).StatusCode);

        // The debrief's data: the grade as it was, the recording's course named, its charts without the course's choice of fields.
        var kept = await school.AttemptAsync(id);
        Assert.Equal(Added, kept.GetProperty("courseId").GetString());
        Assert.Equal(flown.GetProperty("grade").GetRawText(), kept.GetProperty("grade").GetRawText());
        Assert.True((await school.Http.GetAsync($"/api/attempts/{id}/replay")).IsSuccessStatusCode);
        Assert.True((await school.Http.GetAsync($"/api/attempts/{id}/series?field=altitudeFtMsl")).IsSuccessStatusCode);
        // What needs the exercise is refused plainly.
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.PostAsync($"/api/attempts/{id}/regrade", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.PostAsJsonAsync($"/api/attempts/{id}/resume", new { })).StatusCode);

        // The logbook keeps the line and its time, under the course's id, without a lesson title.
        var logbook = await school.Http.GetFromJsonAsync<JsonElement>("/api/logbook");
        var after = Assert.Single(logbook.GetProperty("entries").EnumerateArray());
        Assert.Equal(id, after.GetProperty("id").GetString());
        Assert.Equal(Added, after.GetProperty("courseId").GetString());
        Assert.False(after.TryGetProperty("lesson", out _));
        Assert.Equal(line.GetProperty("seconds").GetDouble(), after.GetProperty("seconds").GetDouble());
        var total = Assert.Single(logbook.GetProperty("totals").GetProperty("perCourse").EnumerateArray());
        Assert.False(total.TryGetProperty("title", out _));
        Assert.True((await school.Http.GetAsync("/api/courses")).IsSuccessStatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/attempts/{id}")).StatusCode);
    }

    [Fact]
    public async Task With_an_additional_folder_a_new_course_goes_there_and_one_that_is_replaced_stays_where_it_is()
    {
        await using var school = await SchoolAsync(extra: true);
        // The folder need not be there yet: the school runs, says so, and makes it when a course is added.
        var folders = (await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("folders").EnumerateArray().ToList();
        Assert.Equal(["main", "extra"], folders.Select(f => f.GetProperty("place").GetString()));
        Assert.Equal([Main, Extra], folders.Select(f => f.GetProperty("path").GetString()));
        Assert.Equal([false, true], folders.Select(f => f.GetProperty("takesNew").GetBoolean()));
        Assert.Equal([true, false], folders.Select(f => f.GetProperty("exists").GetBoolean()));

        await InstalledAsync(school, Archive(Course()));

        Assert.Equal([Added], Names(Extra));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.ExtremeCourseId, TestSchool.NavigationCourseId], Names(Main));
        var courses = await CoursesAsync(school);
        Assert.Equal("extra", courses[Added].GetProperty("place").GetString());
        Assert.Equal("main", courses[There].GetProperty("place").GetString());

        // A course of the main folder is replaced there, not copied into the other.
        var asked = await (await InstallAsync(school, Archive(Course(There, version: 2)))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("main", asked.GetProperty("existing").GetProperty("place").GetString());
        await InstalledAsync(school, Archive(Course(There, version: 2)), replace: true);
        Assert.Equal([Added], Names(Extra));
        Assert.Equal(2, Version((await CoursesAsync(school))[There]));
        Assert.False((await CoursesAsync(school))[There].TryGetProperty("duplicate", out _));

        // Either folder's courses are exported and removed the same way.
        Assert.Equal(HttpStatusCode.OK, (await school.Http.GetAsync($"/api/courses/{Added}/archive")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{Added}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{There}")).StatusCode);
        Assert.Empty(Names(Extra));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.NavigationCourseId], Names(Main));
    }

    [Fact]
    public async Task The_same_course_in_both_folders_is_reported_and_either_copy_can_be_removed()
    {
        await using var school = await SchoolAsync(extra: true);
        // Our course moved to the other drive, and a newer release unpacked over the program: both folders hold it.
        Directory.Move(Course(There, version: Newer), Path.Combine(Directory.CreateDirectory(Extra).FullName, There));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/rescan", null)).StatusCode);

        var listed = (await CoursesAsync(school))[There];
        Assert.Equal(Newer, Version(listed));
        Assert.Equal("extra", listed.GetProperty("place").GetString());
        Assert.Equal("main", listed.GetProperty("duplicate").GetProperty("place").GetString());
        Assert.Equal(Has, listed.GetProperty("duplicate").GetProperty("version").GetInt32());
        Assert.Equal(ThereTitle, listed.GetProperty("duplicate").GetProperty("title").GetString());
        Assert.Empty((await school.Http.GetFromJsonAsync<JsonElement>("/api/courses")).GetProperty("refused").EnumerateArray());

        // Which copy an archive would replace, or which to remove, is never the school's to choose.
        var install = await InstallAsync(school, Archive(Course(There, version: 7)), replace: true);
        Assert.Equal(HttpStatusCode.BadRequest, install.StatusCode);
        Assert.Contains("installed twice", await ErrorAsync(install), StringComparison.Ordinal);
        var remove = await school.Http.DeleteAsync($"/api/courses/{There}");
        Assert.Equal(HttpStatusCode.BadRequest, remove.StatusCode);
        Assert.Contains("which copy", await ErrorAsync(remove), StringComparison.Ordinal);
        Assert.Equal([There], Names(Extra));

        // Each copy is exported under its own version.
        Assert.Equal($"{There}-{Newer}.zip", (await school.Http.GetAsync($"/api/courses/{There}/archive")).Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        Assert.Equal($"{There}-{Has}.zip", (await school.Http.GetAsync($"/api/courses/{There}/archive?place=main")).Content.Headers.ContentDisposition?.FileName?.Trim('"'));

        // The copy being taught is removed: the other one is taught at once.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{There}?place=extra")).StatusCode);
        var left = (await CoursesAsync(school))[There];
        Assert.Equal(Has, Version(left));
        Assert.Equal("main", left.GetProperty("place").GetString());
        Assert.False(left.TryGetProperty("duplicate", out _));
        Assert.Empty(Names(Extra));

        // The other way round: the copy that is not taught is removed, and the one taught stays.
        Directory.Move(Course(There, version: Newer), Path.Combine(Extra, There));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/rescan", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{There}?place=main")).StatusCode);
        var kept = (await CoursesAsync(school))[There];
        Assert.Equal(Newer, Version(kept));
        Assert.Equal("extra", kept.GetProperty("place").GetString());
        Assert.False(kept.TryGetProperty("duplicate", out _));
        Assert.Equal([TestSchool.InstrumentCourseId, TestSchool.CourseId, TestSchool.NavigationCourseId], Names(Main));
    }

    [Fact]
    public async Task A_read_only_main_folder_is_never_written_a_course_is_updated_beside_it_and_removing_it_hides_it()
    {
        await using var school = await ReadOnlySchoolAsync();
        var main = Names(Main);
        var folders = (await ListAsync(school)).GetProperty("folders").EnumerateArray().ToList();
        Assert.Equal([false, true], folders.Select(f => f.GetProperty("writable").GetBoolean()));
        Assert.Equal([false, true], folders.Select(f => f.GetProperty("takesNew").GetBoolean()));

        // A newer version of a course of the read-only folder: asked about as for any course there, then put beside it, where it stands in for it.
        var asked = await (await InstallAsync(school, Archive(Course(There, version: Has + 5)))).Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(asked.GetProperty("installed").GetBoolean());
        Assert.Equal("main", asked.GetProperty("existing").GetProperty("place").GetString());
        await InstalledAsync(school, Archive(Course(There, version: Has + 5)), replace: true);
        Assert.Equal([There], Names(Extra));
        var updated = (await CoursesAsync(school))[There];
        Assert.Equal((Has + 5, "extra"), (Version(updated), updated.GetProperty("place").GetString()));
        Assert.False(updated.TryGetProperty("duplicate", out _));
        Assert.Equal(("main", Has), (updated.GetProperty("covered").GetProperty("place").GetString(), updated.GetProperty("covered").GetProperty("version").GetInt32()));

        // Replacing it again replaces the copy, even with a lower version: the student was asked, and said so.
        await InstalledAsync(school, Archive(Course(There, version: Has + 1)), replace: true);
        Assert.Equal(Has + 1, Version((await CoursesAsync(school))[There]));
        Assert.Single(KeptAside(Extra));

        // Removing it takes the course away whole, also when the page names the copy's folder: the copy is moved aside, and the one in the
        // read-only folder is hidden, not brought back.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{There}?place=extra")).StatusCode);
        Assert.False((await CoursesAsync(school)).ContainsKey(There));
        var hidden = Assert.Single((await ListAsync(school)).GetProperty("hidden").EnumerateArray());
        Assert.Equal((There, "main", ThereTitle, Has), (hidden.GetProperty("id").GetString(), hidden.GetProperty("place").GetString(), hidden.GetProperty("title").GetString(), hidden.GetProperty("version").GetInt32()));
        Assert.Equal([HiddenCourses.File], Names(Extra));

        // Shown again, it is the one of the read-only folder.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/courses/{There}/show", null)).StatusCode);
        Assert.Equal(("main", Has), ((await CoursesAsync(school))[There].GetProperty("place").GetString(), Version((await CoursesAsync(school))[There])));
        Assert.Empty((await ListAsync(school)).GetProperty("hidden").EnumerateArray());
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PostAsync($"/api/courses/{There}/show", null)).StatusCode);

        // Removed once more and then added from a file, it is installed without asking, and is no longer hidden.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{There}")).StatusCode);
        await InstalledAsync(school, Archive(Course(There, version: Has + 2)));
        Assert.Equal("extra", (await CoursesAsync(school))[There].GetProperty("place").GetString());
        Assert.Empty((await ListAsync(school)).GetProperty("hidden").EnumerateArray());

        Assert.Equal(main, Names(Main));
        Assert.Empty(KeptAside(Main));
    }

    [Fact]
    public async Task A_line_voiced_in_a_course_of_a_read_only_folder_copies_the_course_beside_it_first()
    {
        await using var school = await ReadOnlySchoolAsync();
        var lines = await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{There}/voice");
        Assert.False(lines.GetProperty("writable").GetBoolean());
        var line = lines.GetProperty("lines")[0].GetProperty("text").GetString()!;

        using var audio = new ByteArrayContent([0xFF, 0xFB, 0x90, 0x00, 1, 2, 3]);
        var added = await school.Http.PutAsync($"/api/courses/{There}/voice/line?voice=mine&text={Uri.EscapeDataString(line)}", audio);
        Assert.True(added.StatusCode == HttpStatusCode.NoContent, await added.Content.ReadAsStringAsync());

        Assert.Equal([There], Names(Extra));
        Assert.True(File.Exists(Path.Combine(Extra, There, LineAudio.Folder, "mine", LineAudio.FileName(line) + LineAudio.Extension)));
        Assert.Equal(Directory.GetFiles(Path.Combine(Main, There), "*", SearchOption.AllDirectories).Length + 1, Directory.GetFiles(Path.Combine(Extra, There), "*", SearchOption.AllDirectories).Length);
        var copy = (await CoursesAsync(school))[There];
        Assert.Equal(("extra", "main"), (copy.GetProperty("place").GetString(), copy.GetProperty("covered").GetProperty("place").GetString()));
        Assert.True((await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{There}/voice")).GetProperty("writable").GetBoolean());

        // Its audio is taken away again from the copy.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync($"/api/courses/{There}/voice/line?voice=mine&text={Uri.EscapeDataString(line)}")).StatusCode);
        Assert.False(File.Exists(Path.Combine(Extra, There, LineAudio.Folder, "mine", LineAudio.FileName(line) + LineAudio.Extension)));
    }

    [Fact]
    public async Task With_a_read_only_main_folder_and_no_other_the_school_teaches_and_changes_no_course()
    {
        await using var school = await ReadOnlySchoolAsync(extra: false);
        Assert.Equal(4, (await CoursesAsync(school)).Count);
        Assert.False((await ListAsync(school)).GetProperty("folders")[0].GetProperty("takesNew").GetBoolean());

        var install = await InstallAsync(school, Archive(Course()));
        Assert.Equal(HttpStatusCode.Conflict, install.StatusCode);
        Assert.Contains("read-only", await ErrorAsync(install), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.DeleteAsync($"/api/courses/{There}")).StatusCode);
        Assert.Equal(4, (await CoursesAsync(school)).Count);
    }

    [Fact]
    public void A_list_of_hidden_courses_that_cannot_be_read_hides_nothing()
    {
        var main = Directory.CreateDirectory(Path.Combine(_root, "main")).FullName;
        var extra = Directory.CreateDirectory(Path.Combine(_root, "extra")).FullName;
        Directory.Move(Course(), Path.Combine(main, Added));
        File.WriteAllText(Path.Combine(extra, HiddenCourses.File), "{ not a list");
        Assert.NotNull(new CourseLibrary(main, extra, mainReadOnly: true).Find(Added));

        HiddenCourses.Hide(extra, Added);
        var library = new CourseLibrary(main, extra, mainReadOnly: true);
        Assert.Null(library.Find(Added));
        Assert.Equal(Added, Assert.Single(library.Hidden).Id);
        // In a folder the school writes, a name on the list hides nothing: removing a course there moves it aside.
        Assert.NotNull(new CourseLibrary(main, extra).Find(Added));
    }

    [Fact]
    public void The_library_reads_both_folders_and_swaps_what_it_knows_at_once()
    {
        var main = Directory.CreateDirectory(Path.Combine(_root, "main")).FullName;
        var extra = Directory.CreateDirectory(Path.Combine(_root, "extra")).FullName;
        Directory.Move(Course("own"), Path.Combine(main, "own"));
        var library = new CourseLibrary(main, extra);
        var before = library.Courses;
        var held = library.Require("own");

        Directory.Move(Course(), Path.Combine(extra, Added));
        Directory.CreateDirectory(Path.Combine(extra, ".incoming", "half-unpacked"));
        Assert.Null(library.Find(Added));
        library.Reload();

        Assert.Equal([Added, "own"], library.Courses.Select(c => c.Id));
        Assert.Equal(CoursePlaces.Extra, library.PlaceOf(Added));
        Assert.Equal(CoursePlaces.Main, library.PlaceOf("own"));
        Assert.Null(library.PlaceOf("no-such-course"));
        Assert.Equal(CoursePlaces.Extra, library.NewCoursesPlace);
        Assert.Empty(library.Refused);
        Assert.True(library.IsPrompt(OwnLine));
        // What was handed out before the reload is whole and unchanged: a recording in progress keeps the exercise it began with.
        Assert.Equal(["own"], before.Select(c => c.Id));
        Assert.NotSame(held, library.Require("own"));
        Assert.NotNull(held.Find(Flown));
    }

    [Theory]
    [InlineData(1, 2, CoursePlaces.Extra)]
    [InlineData(2, 1, CoursePlaces.Main)]
    [InlineData(3, 3, CoursePlaces.Main)]
    public void Of_two_copies_the_higher_version_is_taught_and_the_main_folders_when_they_are_equal(int inMain, int inExtra, string taught)
    {
        var main = Directory.CreateDirectory(Path.Combine(_root, "main")).FullName;
        var extra = Directory.CreateDirectory(Path.Combine(_root, "extra")).FullName;
        Directory.Move(Course(version: inMain), Path.Combine(main, Added));
        // Only the copy in the additional folder says this line: what is spoken follows the copy taught.
        const string Theirs = "Hold it level, as the other copy says.";
        Directory.Move(Course(version: inExtra, more: course => Change(course, FlownFile, OwnLine, Theirs)), Path.Combine(extra, Added));

        var library = new CourseLibrary(main, extra);

        var other = taught == CoursePlaces.Main ? CoursePlaces.Extra : CoursePlaces.Main;
        Assert.Equal(taught, library.PlaceOf(Added));
        Assert.Equal(Math.Max(inMain, inExtra), library.Require(Added).Manifest.Version);
        Assert.Equal(Path.Combine(taught == CoursePlaces.Main ? main : extra, Added), library.Require(Added).Folder);
        Assert.Equal(new CourseCopy(other, taught == CoursePlaces.Main ? inExtra : inMain, "Added course"), library.Duplicate(Added));
        Assert.Equal(taught == CoursePlaces.Extra, library.IsPrompt(Theirs));
        Assert.Equal(taught == CoursePlaces.Main, library.IsPrompt(OwnLine));
        Assert.Empty(library.Refused);
        Assert.Single(library.Courses);
    }

    [Fact]
    public void A_copy_that_cannot_be_read_is_refused_in_its_folder_and_the_other_is_taught()
    {
        var main = Directory.CreateDirectory(Path.Combine(_root, "main")).FullName;
        var extra = Directory.CreateDirectory(Path.Combine(_root, "extra")).FullName;
        Directory.Move(Course(version: 9, more: course => File.Delete(Path.Combine(course, "course.json"))), Path.Combine(main, Added));
        Directory.Move(Course(version: 1), Path.Combine(extra, Added));

        var library = new CourseLibrary(main, extra);

        Assert.Equal(CoursePlaces.Extra, library.PlaceOf(Added));
        Assert.Null(library.Duplicate(Added));
        var refused = Assert.Single(library.Refused);
        Assert.Equal((Added, CoursePlaces.Main), (refused.Folder, refused.Place));

        // The main folder named again as the additional one is no second folder.
        var once = new CourseLibrary(extra, extra + Path.DirectorySeparatorChar);
        Assert.Null(once.ExtraFolder);
        Assert.Equal(CoursePlaces.Main, once.NewCoursesPlace);
        Assert.Null(once.Duplicate(Added));
    }
}
