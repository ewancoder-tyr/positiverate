using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>
/// The voice of a course: the order a line's sound is looked for in, for the course being flown; one line's audio added, replaced, and
/// removed; the list of lines a script reads; voice kept through an update; and a course voiced with Piper.
/// </summary>
public sealed class CourseVoiceTests : IDisposable
{
    /// <summary>The two lines the three-line course says in its exercises, and one the school says in every course.</summary>
    private const string Ten = "Maintain straight and level for ten seconds.";
    private const string Thirty = "Maintain straight and level for thirty seconds. Eyes outside, with only a glance at the instruments.";
    private const string Passed = "Not passed. Once more.";

    /// <summary>
    /// The three-line course of the tests' fixtures (no course of the school), and a copy of it under another id that says the same words.
    /// These tests name every line a course says and count them, which none of our own courses allows.
    /// </summary>
    private const string First = "test";
    private const string Sky = "sky";

    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-voice-" + Guid.NewGuid().ToString("N"));

    private string Courses => Path.Combine(_root, "courses");

    private string Packs => Path.Combine(_root, "packs");

    public CourseVoiceTests()
    {
        Copy(TestCourses.ThreeLines, Path.Combine(Courses, First));
        Copy(TestCourses.ThreeLines, Path.Combine(Courses, Sky));
        Change(Path.Combine(Courses, Sky), "manifest.json", "\"id\": \"test\"", "\"id\": \"sky\"");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>Copies a course without any voice folder: each test adds its own.</summary>
    private static void Copy(string from, string to)
    {
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            if (Path.GetRelativePath(from, file).StartsWith("voice", StringComparison.Ordinal)) continue;
            var copy = Path.Combine(to, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    private static void Change(string folder, string file, string from, string to)
    {
        var path = Path.Combine(folder, file);
        var text = File.ReadAllText(path);
        Assert.Contains(from, text, StringComparison.Ordinal);
        File.WriteAllText(path, text.Replace(from, to, StringComparison.Ordinal));
    }

    /// <summary>Bytes that begin as an mp3 frame does and then say who made them, so a test can tell one sound from another.</summary>
    private static byte[] Mp3(string said) => [0xFF, 0xFB, 0x90, 0x00, .. Encoding.UTF8.GetBytes(said)];

    private static string File32(string line) => LineAudio.FileName(line) + ".mp3";

    /// <summary>Bytes that begin as Opus in an Ogg file does and then say who made them.</summary>
    private static byte[] Opus(string said) => [.. "OggS"u8, 0, 2, .. new byte[20], 1, 19, .. "OpusHead"u8, 1, 1, .. new byte[9], .. Encoding.UTF8.GetBytes(said)];

    private static string OpusFile(string line) => LineAudio.FileName(line) + ".opus";

    /// <summary>Puts a line's audio into a voice pack of the school.</summary>
    private void Pack(string id, params string[] lines)
    {
        Directory.CreateDirectory(Path.Combine(Packs, id));
        File.WriteAllText(Path.Combine(Packs, id, "pack.json"), "{}");
        foreach (var line in lines) File.WriteAllBytes(Path.Combine(Packs, id, File32(line)), Mp3("pack " + id));
    }

    /// <summary>The voice the tests add lines to through the school.</summary>
    private const string Mine = "mine";

    /// <summary>Puts a line's audio into a folder of a course, by hand: one of its voices ("voice/us"), or its fallback folder.</summary>
    private void Carry(string course, string folder, string line, string said)
    {
        Directory.CreateDirectory(Path.Combine(Courses, course, folder));
        File.WriteAllBytes(Path.Combine(Courses, course, folder, File32(line)), Mp3(said));
    }

    private Task<TestSchool> SchoolAsync(Dictionary<string, string?>? more = null)
    {
        var settings = new Dictionary<string, string?> { ["Speech:PackDir"] = Packs, ["Speech:DefaultVoice"] = "us", ["Speech:FallbackVoice"] = "piper" };
        foreach (var (key, value) in more ?? []) settings[key] = value;
        return TestSchool.StartAsync(Courses, settings: settings);
    }

    private static string Speech(string line, string? course = null, string? voice = null) =>
        $"/api/speech?text={Uri.EscapeDataString(line)}" + (course is null ? "" : $"&course={course}") + (voice is null ? "" : $"&voice={voice}");

    /// <summary>What is heard for a line: who made the bytes served, and where the server says they came from.</summary>
    private static async Task<(string Said, string Source)> HeardAsync(TestSchool school, string line, string? course = null, string? voice = null)
    {
        var response = await school.Http.GetAsync(Speech(line, course, voice));
        if (response.StatusCode == HttpStatusCode.NotFound) return ("nothing", "none");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("audio/mpeg", response.Content.Headers.ContentType?.MediaType);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        return (Encoding.UTF8.GetString(bytes.AsSpan(4)), response.Headers.GetValues(SchoolEndpoints.SourceHeader).Single());
    }

    private static string LineAddress(string course, string line, string voice = Mine) => $"/api/courses/{course}/voice/line?voice={Uri.EscapeDataString(voice)}&text={Uri.EscapeDataString(line)}";

    private static async Task<HttpResponseMessage> AddAsync(TestSchool school, string course, string line, byte[] audio, string voice = Mine)
    {
        using var body = new ByteArrayContent(audio);
        return await school.Http.PutAsync(LineAddress(course, line, voice), body);
    }

    private static async Task<string[]> VoicesAsync(TestSchool school, string? course) =>
        [.. (await school.Http.GetFromJsonAsync<JsonElement>("/api/speech/voices" + (course is null ? "" : $"?course={course}"))).EnumerateArray().Select(voice => voice.GetProperty("id").GetString()!)];

    private static async Task<string> ErrorAsync(HttpResponseMessage response) =>
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString()!;

    private static async Task<Dictionary<string, JsonElement>> LinesAsync(TestSchool school, string course, string? voice = null) =>
        (await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{course}/voice" + (voice is null ? "" : $"?voice={voice}")))
            .GetProperty("lines").EnumerateArray().Where(line => !line.TryGetProperty("instructor", out _)).ToDictionary(line => line.GetProperty("text").GetString()!);

    private static string Kind(JsonElement line) => line.GetProperty("source").GetProperty("kind").GetString()!;

    [Fact]
    public async Task A_line_is_said_by_the_chosen_voice_in_this_course_then_in_another_then_by_the_fallback_and_never_by_another_voice()
    {
        Pack("piper", Ten);
        Carry(Sky, "voice/us", Ten, "sky's us");
        Carry(Sky, "voice/uk", Thirty, "sky's uk");
        Carry(First, "voice/uk", Passed, "the first course's uk");
        await using var school = await SchoolAsync();

        // 1. The chosen voice, as the course carries it.
        Assert.Equal(("sky's us", "course:us"), await HeardAsync(school, Ten, Sky, "us"));
        Assert.Equal(("sky's uk", "course:uk"), await HeardAsync(school, Thirty, Sky, "uk"));
        // 2. The same voice of another installed course that says the same words: here a line the school says in every course.
        Assert.Equal(("the first course's uk", "shared:test"), await HeardAsync(school, Passed, Sky, "uk"));
        Assert.Equal(("sky's us", "shared:sky"), await HeardAsync(school, Ten, First, "us"));
        // What the chosen voice lacks everywhere is the fallback's: another voice has the line and is not asked.
        Assert.Equal(("pack piper", "fallback"), await HeardAsync(school, Ten, Sky, "uk"));
        // No voice chosen, or one no course has: the first voice there is, the school's default one.
        Assert.Equal(("sky's us", "course:us"), await HeardAsync(school, Ten, Sky));
        Assert.Equal(("sky's us", "course:us"), await HeardAsync(school, Ten, Sky, "fr"));
        // A line nothing has: nothing, which the page then says itself.
        Assert.Equal(("nothing", "none"), await HeardAsync(school, Thirty, Sky, "us"));

        // 5. Another course's fallback audio of the same words, when nothing nearer has the line.
        Carry(First, LineAudio.FallbackFolder, Thirty, "the first course's fallback");
        Assert.Equal(("the first course's fallback", "other:test"), await HeardAsync(school, Thirty, Sky, "us"));
        // 4. The school's fallback pack before another course's.
        Pack("piper", Ten, Thirty);
        Assert.Equal(("pack piper", "fallback"), await HeardAsync(school, Thirty, Sky, "us"));
        // 3. The course's own fallback audio before the school's.
        Carry(Sky, LineAudio.FallbackFolder, Thirty, "sky's fallback");
        Assert.Equal(("sky's fallback", "fallback"), await HeardAsync(school, Thirty, Sky, "us"));
        // The chosen voice in another course before any fallback, and in this course before that.
        Carry(First, "voice/us", Thirty, "the first course's us");
        Assert.Equal(("the first course's us", "shared:test"), await HeardAsync(school, Thirty, Sky, "us"));
        Carry(Sky, "voice/us", Thirty, "sky's us, later");
        Assert.Equal(("sky's us, later", "course:us"), await HeardAsync(school, Thirty, Sky, "us"));
    }

    [Fact]
    public async Task The_voices_to_choose_are_those_of_every_installed_course_the_default_one_first()
    {
        // A folder of recordings beside the program is not a voice: only courses carry voices.
        Pack("us", Passed);
        Pack("piper", Passed);
        Carry(Sky, "voice/uk", Ten, "sky's uk");
        Carry(Sky, "voice/gruff-old-man", Ten, "sky's third");
        Carry(First, "voice/uk", Ten, "the first course's uk");
        Carry(First, "voice/us", Ten, "the first course's us");
        File.WriteAllText(Path.Combine(Courses, First, "voice", "us", "pack.json"), """{ "label": "American" }""");
        File.WriteAllText(Path.Combine(Courses, First, "voice", "uk", "pack.json"), """{ "label": "British" }""");
        File.WriteAllText(Path.Combine(Courses, Sky, "voice", "uk", "pack.json"), """{ "label": "Sky's British" }""");
        await using var school = await SchoolAsync();

        async Task<List<(string?, string?)>> Named(string? course) =>
            [.. (await school.Http.GetFromJsonAsync<JsonElement>("/api/speech/voices" + (course is null ? "" : $"?course={course}"))).EnumerateArray().Select(voice => (voice.GetProperty("id").GetString(), voice.GetProperty("label").GetString()))];

        // A voice is called as the course being flown calls it, else as another course does, else by its folder.
        Assert.Equal([("us", "American"), ("gruff-old-man", "gruff-old-man"), ("uk", "Sky's British"), ("piper", "Piper (synthetic)")], await Named(Sky));
        Assert.Equal([("us", "American"), ("gruff-old-man", "gruff-old-man"), ("uk", "British"), ("piper", "Piper (synthetic)")], await Named(First));
        Assert.Equal(["us", "gruff-old-man", "uk", "piper"], await VoicesAsync(school, null));
        Assert.Equal(["us", "gruff-old-man", "uk", "piper"], await VoicesAsync(school, "gone"));
        Assert.Equal(("nothing", "none"), await HeardAsync(school, Thirty, Sky, "us"));
    }

    [Fact]
    public async Task A_voice_is_heard_with_no_course_too_and_only_lines_a_course_says_are_spoken()
    {
        Pack("piper", Ten);
        Carry(Sky, "voice/us", Ten, "sky's us");
        await using var school = await SchoolAsync();

        Assert.Equal(("sky's us", "course:us"), await HeardAsync(school, Ten, Sky, "us"));
        // With no course, and with a course that is not installed: whichever course has the voice and the line.
        Assert.Equal(("sky's us", "shared:sky"), await HeardAsync(school, Ten, voice: "us"));
        Assert.Equal(("sky's us", "shared:sky"), await HeardAsync(school, Ten, "gone", "us"));
        // Only what some installed course says is ever spoken, whatever course is named.
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync(Speech("Anything", Sky))).StatusCode);
    }

    [Fact]
    public async Task A_courses_own_recording_of_a_line_is_heard_in_it_before_another_courses()
    {
        Carry(First, "voice/us", Passed, "the first course's Passed");
        await using var school = await SchoolAsync();
        Assert.Equal(("the first course's Passed", "shared:test"), await HeardAsync(school, Passed, Sky, "us"));

        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(school, Sky, Passed, Mp3("sky says Passed"), "us")).StatusCode);

        Assert.Equal(("sky says Passed", "course:us"), await HeardAsync(school, Passed, Sky, "us"));
        Assert.Equal(("the first course's Passed", "course:us"), await HeardAsync(school, Passed, First, "us"));
    }

    [Fact]
    public async Task The_synthetic_voice_can_be_chosen_and_then_says_every_line_whatever_the_recorded_voices_have()
    {
        Pack("piper", Ten, Passed);
        Carry(Sky, "voice/us", Ten, "sky's us");
        Carry(Sky, "voice-fallback", Thirty, "sky's fallback");
        await using var school = await SchoolAsync();

        // It is offered last, after the recorded voices, and never as a voice to give lines to.
        Assert.Equal(["us", "piper"], await VoicesAsync(school, Sky));
        var page = await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{Sky}/voice");
        Assert.Equal(["us"], page.GetProperty("voices").EnumerateArray().Select(v => v.GetProperty("id").GetString()));

        // A device that chose nothing hears the recorded voice; one that chose the synthetic voice hears the fallback audio of every line.
        Assert.Equal(("sky's us", "course:us"), await HeardAsync(school, Ten, Sky));
        Assert.Equal(("pack piper", "fallback"), await HeardAsync(school, Ten, Sky, "piper"));
        Assert.Equal(("sky's fallback", "fallback"), await HeardAsync(school, Thirty, Sky, "piper"));
        Assert.Equal(("pack piper", "fallback"), await HeardAsync(school, Passed, Sky, "piper"));
    }

    [Fact]
    public async Task A_line_kept_as_an_opus_file_is_served_as_one_and_an_mp3_added_takes_its_place()
    {
        // As a release carries its audio: the school's pack, the course's voice, and its fallback, all Opus.
        Directory.CreateDirectory(Path.Combine(Packs, "piper"));
        File.WriteAllText(Path.Combine(Packs, "piper", "pack.json"), "{}");
        File.WriteAllBytes(Path.Combine(Packs, "piper", OpusFile(Passed)), Opus("pack piper"));
        Directory.CreateDirectory(Path.Combine(Courses, Sky, "voice", Mine));
        File.WriteAllBytes(Path.Combine(Courses, Sky, "voice", Mine, OpusFile(Ten)), Opus("the release's Ten"));
        Directory.CreateDirectory(Path.Combine(Courses, Sky, "voice-fallback"));
        File.WriteAllBytes(Path.Combine(Courses, Sky, "voice-fallback", OpusFile(Thirty)), Opus("the release's fallback"));
        await using var school = await SchoolAsync();

        foreach (var (line, said) in new[] { (Ten, "the release's Ten"), (Thirty, "the release's fallback"), (Passed, "pack piper") })
        {
            var heard = await school.Http.GetAsync(Speech(line, Sky, Mine));
            Assert.Equal("audio/ogg; codecs=opus", heard.Content.Headers.ContentType?.ToString());
            Assert.Equal(Opus(said), await heard.Content.ReadAsByteArrayAsync());
        }

        Assert.Equal("course", Kind((await LinesAsync(school, Sky, Mine))[Ten]));

        // The student's own recording takes the line: one file a line, so the Opus file goes.
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(school, Sky, Ten, Mp3("my own recording"))).StatusCode);
        Assert.Equal(("my own recording", "course:mine"), await HeardAsync(school, Ten, Sky, Mine));
        Assert.Equal([File32(Ten)], Directory.GetFiles(Path.Combine(Courses, Sky, "voice", Mine)).Select(Path.GetFileName));

        // And an Opus file can be given as well as an mp3.
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(school, Sky, Ten, Opus("my own, as Opus"))).StatusCode);
        Assert.Equal([OpusFile(Ten)], Directory.GetFiles(Path.Combine(Courses, Sky, "voice", Mine)).Select(Path.GetFileName));
        Assert.Equal(Opus("my own, as Opus"), await (await school.Http.GetAsync(Speech(Ten, Sky, Mine))).Content.ReadAsByteArrayAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync(LineAddress(Sky, Ten))).StatusCode);
        Assert.False(Directory.Exists(Path.Combine(Courses, Sky, "voice", Mine)));
    }

    [Fact]
    public async Task A_lines_audio_is_added_to_a_voice_heard_at_once_and_removed_and_the_fallback_is_back()
    {
        Pack("piper", Ten);
        await using var school = await SchoolAsync();
        var before = await school.Http.GetAsync(Speech(Ten, Sky, Mine));
        Assert.Equal("no-cache", before.Headers.CacheControl?.ToString());
        var packTag = before.Headers.ETag!;
        Assert.Equal(["piper"], await VoicesAsync(school, Sky));

        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(school, Sky, Ten, Mp3("my own recording"))).StatusCode);

        // No reload: the voice is begun, the file is in its folder under the line's name, and served for that course.
        Assert.Equal(Mp3("my own recording"), File.ReadAllBytes(Path.Combine(Courses, Sky, "voice", Mine, File32(Ten))));
        Assert.Equal([Mine], Directory.GetFileSystemEntries(Path.Combine(Courses, Sky, "voice")).Select(Path.GetFileName));
        Assert.Equal([File32(Ten)], Directory.GetFileSystemEntries(Path.Combine(Courses, Sky, "voice", Mine)).Select(Path.GetFileName));
        Assert.Equal([Mine, "piper"], await VoicesAsync(school, Sky));
        Assert.Equal(("my own recording", "course:mine"), await HeardAsync(school, Ten, Sky, Mine));
        Assert.Equal("course", Kind((await LinesAsync(school, Sky, Mine))[Ten]));
        // It is the course's only voice, so a device that chose none hears it too.
        Assert.Equal("course", Kind((await LinesAsync(school, Sky))[Ten]));
        // The other course says the same words and has no recording of them: it takes this one.
        Assert.Equal("shared", Kind((await LinesAsync(school, First, Mine))[Ten]));
        // A browser that kept the fallback's sound is told it is another now, at the same address.
        using var again = new HttpRequestMessage(HttpMethod.Get, Speech(Ten, Sky, Mine));
        again.Headers.IfNoneMatch.Add(packTag);
        var changed = await school.Http.SendAsync(again);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.NotEqual(packTag, changed.Headers.ETag);
        using var unchanged = new HttpRequestMessage(HttpMethod.Get, Speech(Ten, Sky, Mine));
        unchanged.Headers.IfNoneMatch.Add(changed.Headers.ETag!);
        Assert.Equal(HttpStatusCode.NotModified, (await school.Http.SendAsync(unchanged)).StatusCode);

        // Another one in its place.
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(school, Sky, Ten, Mp3("a better take"))).StatusCode);
        Assert.Equal(("a better take", "course:mine"), await HeardAsync(school, Ten, Sky, Mine));

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.DeleteAsync(LineAddress(Sky, Ten))).StatusCode);

        // The voice said nothing else, so it is gone with its last line.
        Assert.Equal(("pack piper", "fallback"), await HeardAsync(school, Ten, Sky, Mine));
        Assert.False(Directory.Exists(Path.Combine(Courses, Sky, "voice", Mine)));
        Assert.Equal(["piper"], await VoicesAsync(school, Sky));
        using var back = new HttpRequestMessage(HttpMethod.Get, Speech(Ten, Sky, Mine));
        back.Headers.IfNoneMatch.Add(changed.Headers.ETag!);
        Assert.Equal(packTag, (await school.Http.SendAsync(back)).Headers.ETag);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.DeleteAsync(LineAddress(Sky, Ten))).StatusCode);
    }

    [Fact]
    public async Task A_file_that_is_wrong_is_refused_with_a_plain_reason_and_nothing_is_written()
    {
        await using var school = await SchoolAsync();

        var text = await AddAsync(school, Sky, Ten, "These are just words."u8.ToArray());
        Assert.Equal(HttpStatusCode.BadRequest, text.StatusCode);
        Assert.Contains("not an mp3", await ErrorAsync(text), StringComparison.Ordinal);
        var wav = await AddAsync(school, Sky, Ten, [.. "RIFF"u8, 0, 0, 0, 0, .. "WAVEfmt "u8]);
        Assert.Contains("not an mp3", await ErrorAsync(wav), StringComparison.Ordinal);
        var empty = await AddAsync(school, Sky, Ten, []);
        Assert.Contains("empty", await ErrorAsync(empty), StringComparison.Ordinal);
        var large = await AddAsync(school, Sky, Ten, [.. Mp3(""), .. new byte[LineAudio.MaxBytes]]);
        Assert.Equal(HttpStatusCode.BadRequest, large.StatusCode);
        Assert.Contains("larger than 2 MB", await ErrorAsync(large), StringComparison.Ordinal);
        // A line the course does not say, even one letter off, and a line only our own course says.
        var unknown = await AddAsync(school, Sky, Ten.TrimEnd('.'), Mp3("x"));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Contains("does not say that line", await ErrorAsync(unknown), StringComparison.Ordinal);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(school, "gone", Ten, Mp3("x"))).StatusCode);
        // A voice's name is its folder's: nothing that could be a path, and nothing but plain lower case.
        foreach (var name in new[] { "..", "../voice-fallback", "My Voice", "a/b", "" })
        {
            var badly = await AddAsync(school, Sky, Ten, Mp3("x"), name);
            Assert.Equal(HttpStatusCode.BadRequest, badly.StatusCode);
            if (name.Length > 0) Assert.Contains("voice's name", await ErrorAsync(badly), StringComparison.Ordinal);
            Assert.Equal(HttpStatusCode.BadRequest, (await school.Http.DeleteAsync(LineAddress(Sky, Ten, name))).StatusCode);
        }

        // Another web site can't put audio into a course.
        using var foreign = new HttpRequestMessage(HttpMethod.Put, LineAddress(Sky, Ten)) { Content = new ByteArrayContent(Mp3("x")) };
        foreign.Headers.Add("Origin", "https://elsewhere.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await school.Http.SendAsync(foreign)).StatusCode);

        Assert.False(Directory.Exists(Path.Combine(Courses, Sky, "voice")));
        Assert.False(Directory.Exists(Path.Combine(Courses, Sky, "voice-fallback")));
    }

    [Fact]
    public async Task The_lines_of_a_course_are_listed_with_their_file_names_and_sources_in_a_voice_for_a_script()
    {
        Carry(First, "voice/us", Passed, "the first course's Passed");
        Carry(Sky, "voice/us", Ten, "sky's us");
        Carry(Sky, LineAudio.FallbackFolder, Thirty, "fallback");
        await using var school = await SchoolAsync();

        var voice = await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{Sky}/voice?voice=us");

        Assert.Equal(Sky, voice.GetProperty("courseId").GetString());
        Assert.Equal(Path.Combine(Courses, Sky, "voice"), voice.GetProperty("folder").GetString());
        Assert.Equal(["us"], voice.GetProperty("voices").EnumerateArray().Select(v => v.GetProperty("id").GetString()));
        Assert.Equal("us", voice.GetProperty("voice").GetString());
        Assert.Equal(LineAudio.Rule, voice.GetProperty("rule").GetString());
        Assert.Equal(LineAudio.MaxBytes, voice.GetProperty("maxBytes").GetInt32());
        Assert.False(voice.GetProperty("piper").GetProperty("available").GetBoolean());
        var lines = voice.GetProperty("lines").EnumerateArray().ToList();
        // Every line the course says and every line the school says in it, each once.
        Assert.Equal(EngineLines.All.Count + 3, lines.Count);
        var plain = lines.ToDictionary(line => line.GetProperty("text").GetString()!);
        Assert.Equal(("course", "us", false), (Kind(plain[Ten]), plain[Ten].GetProperty("source").GetProperty("from").GetString(), plain[Ten].GetProperty("engine").GetBoolean()));
        Assert.Equal(LineAudio.FileName(Ten), plain[Ten].GetProperty("file").GetString());
        Assert.Equal("fallback", Kind(plain[Thirty]));
        Assert.Equal(("shared", "test", true), (Kind(plain[Passed]), plain[Passed].GetProperty("source").GetProperty("from").GetString(), plain[Passed].GetProperty("engine").GetBoolean()));
        Assert.Equal("none", Kind(plain["Establish straight and level flight."]));

        // Asked for a voice no course has, the answer is given for the first there is, and says so.
        Assert.Equal("us", (await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{Sky}/voice?voice=fr")).GetProperty("voice").GetString());
        // Asked exactly, for a voice about to be begun: every line is still the fallback's.
        var begun = await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{Sky}/voice?voice=fr&exact=true");
        Assert.Equal("fr", begun.GetProperty("voice").GetString());
        Assert.DoesNotContain(begun.GetProperty("lines").EnumerateArray(), line => Kind(line) is "course" or "shared");
        Assert.Equal("us", (await school.Http.GetFromJsonAsync<JsonElement>($"/api/courses/{Sky}/voice?voice=Not%20A%20Name&exact=true")).GetProperty("voice").GetString());

        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.GetAsync($"/api/courses/gone/voice")).StatusCode);
    }

    [Fact]
    public void The_naming_rule_names_a_file_as_its_own_example_says()
    {
        Assert.Contains($"\"{Passed}\" is the file {LineAudio.FileName(Passed)}.mp3", LineAudio.Rule, StringComparison.Ordinal);
        Assert.Equal("8FD63E6B4336409D1396A063BE2EF8A6", LineAudio.FileName(Passed));
    }

    [Fact]
    public async Task Voice_added_to_a_course_is_kept_when_the_course_is_replaced_for_the_lines_the_new_version_still_says()
    {
        await using var school = await SchoolAsync();
        await AddAsync(school, Sky, Ten, Mp3("my Ten"));
        await AddAsync(school, Sky, Thirty, Mp3("my Thirty"));
        await AddAsync(school, Sky, Passed, Mp3("my Passed"));
        // Version 2 says Ten in other words, and brings its own voice of Thirty.
        var next = Path.Combine(_root, "next", Sky);
        Copy(TestCourses.ThreeLines, next);
        Change(next, "manifest.json", "\"id\": \"test\"", "\"id\": \"sky\"");
        Change(next, "manifest.json", "\"version\": 1", "\"version\": 2");
        Change(next, "exercises/mock-level-10.json", Ten, "Hold it level for ten seconds.");
        Directory.CreateDirectory(Path.Combine(next, "voice", Mine));
        File.WriteAllBytes(Path.Combine(next, "voice", Mine, File32(Thirty)), Mp3("the author's Thirty"));
        using var archive = new MemoryStream();
        System.IO.Compression.ZipFile.CreateFromDirectory(next, archive, System.IO.Compression.CompressionLevel.Fastest, includeBaseDirectory: true);

        using var body = new ByteArrayContent(archive.ToArray());
        var installed = await (await school.Http.PostAsync("/api/courses?replace=true", body)).Content.ReadFromJsonAsync<JsonElement>();

        Assert.True(installed.GetProperty("installed").GetBoolean());
        // Only the school's own line: Ten is no longer said, and Thirty has the new version's own voice.
        Assert.Equal(1, installed.GetProperty("voiceKept").GetInt32());
        Assert.Equal(("my Passed", "course:mine"), await HeardAsync(school, Passed, Sky, Mine));
        Assert.Equal(("the author's Thirty", "course:mine"), await HeardAsync(school, Thirty, Sky, Mine));
        Assert.Equal([File32(Passed), File32(Thirty)], Directory.GetFiles(Path.Combine(Courses, Sky, "voice", Mine)).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray().Order(StringComparer.Ordinal));
        // The earlier version is kept aside with everything that was added to it.
        var kept = Directory.GetDirectories(Path.Combine(Courses, RemovedCourses.Folder)).Single();
        Assert.Equal(Mp3("my Ten"), File.ReadAllBytes(Path.Combine(kept, Sky, "voice", Mine, File32(Ten))));
    }

    [Fact]
    public async Task Without_piper_a_course_can_not_be_voiced_and_the_school_says_what_is_missing()
    {
        await using var school = await SchoolAsync();

        var refused = await school.Http.PostAsync($"/api/courses/{Sky}/voice/piper", null);

        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("Piper was not found", await ErrorAsync(refused), StringComparison.Ordinal);
        Assert.False((await school.Http.GetFromJsonAsync<JsonElement>("/api/voicing")).GetProperty("running").GetBoolean());
    }

    /// <summary>A stand-in for Piper and for lame, as two shell scripts: the first writes a file per line as the real one does, the second makes "an mp3" of it.</summary>
    private Dictionary<string, string?> StandInPiper(string voiceLine = "")
    {
        var piper = Path.Combine(_root, "piper");
        var lame = Path.Combine(_root, "lame");
        var model = Path.Combine(_root, "voice.onnx");
        File.WriteAllText(model, "a voice");
        File.WriteAllText(piper, $$"""
            #!/bin/sh
            if [ "$1" = "--help" ]; then echo "--model FILE --json-input"; exit 0; fi
            while IFS= read -r line; do
              {{voiceLine}}
              file=$(printf '%s' "$line" | sed 's/.*"output_file":"\([^"]*\)".*/\1/')
              printf 'spoken by the stand-in' > "$file"
            done
            """.Replace("\r\n", "\n", StringComparison.Ordinal));
        File.WriteAllText(lame, """
            #!/bin/sh
            printf '\377\373\220\000' > "$7"
            cat "$6" >> "$7"
            """.Replace("\r\n", "\n", StringComparison.Ordinal));
        if (!OperatingSystem.IsWindows()) foreach (var script in new[] { piper, lame }) File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return new() { ["Speech:PiperPath"] = piper, ["Speech:VoicePath"] = model, ["Speech:EncoderPath"] = lame };
    }

    private static async Task<JsonElement> VoicedAsync(TestSchool school)
    {
        JsonElement state = default;
        await TestSchool.UntilAsync(async () => !(state = await school.Http.GetFromJsonAsync<JsonElement>("/api/voicing")).GetProperty("running").GetBoolean());
        return state;
    }

    [Fact]
    public async Task Piper_voices_the_lines_that_have_no_sound_into_the_courses_fallback_folder_and_is_never_heard_before_a_recording()
    {
        if (OperatingSystem.IsWindows()) return;

        const string Level = "Establish straight and level flight.";
        Pack("piper", Ten, Passed);
        await using var school = await SchoolAsync(StandInPiper());
        var silent = (await LinesAsync(school, Sky)).Values.Where(line => Kind(line) is "none" or "piper").Select(line => line.GetProperty("text").GetString()!).ToList();
        await AddAsync(school, Sky, Thirty, Mp3("my own Thirty"));
        Assert.Contains(Level, silent);
        Assert.DoesNotContain(Ten, silent);

        var started = await school.Http.PostAsync($"/api/courses/{Sky}/voice/piper", null);
        Assert.Equal(HttpStatusCode.OK, started.StatusCode);
        var state = await VoicedAsync(school);

        Assert.Equal((Sky, silent.Count, silent.Count, false), (state.GetProperty("courseId").GetString(), state.GetProperty("total").GetInt32(), state.GetProperty("done").GetInt32(), state.TryGetProperty("failed", out var failed) && failed.GetBoolean()));
        Assert.Contains($"{silent.Count} lines", state.GetProperty("message").GetString(), StringComparison.Ordinal);
        // Every line now has a sound, and what had one kept it: the school's fallback, and the student's own voice.
        var lines = await LinesAsync(school, Sky);
        Assert.DoesNotContain(lines.Values, line => Kind(line) is "none" or "piper");
        Assert.Equal(("pack piper", "fallback"), await HeardAsync(school, Ten, Sky));
        Assert.Equal(("my own Thirty", "course:mine"), await HeardAsync(school, Thirty, Sky, Mine));
        // The student's voice says the line, and it still got fallback audio: with another voice chosen, or none, it would have had no sound.
        Assert.Contains(Thirty, silent);
        Assert.True(File.Exists(Path.Combine(Courses, Sky, LineAudio.FallbackFolder, File32(Thirty))));
        Assert.Equal(("spoken by the stand-in", "fallback"), await HeardAsync(school, Level, Sky));
        // Piper's audio lies in the fallback folder and nowhere else: the course's voices hold only what the student put there.
        Assert.Equal(silent.Count, Directory.GetFileSystemEntries(Path.Combine(Courses, Sky, LineAudio.FallbackFolder)).Length);
        Assert.All(Directory.GetFileSystemEntries(Path.Combine(Courses, Sky, LineAudio.FallbackFolder)), file => Assert.True(LineAudio.IsName(Path.GetFileNameWithoutExtension(file)) && file.EndsWith(".mp3", StringComparison.Ordinal)));
        Assert.Equal([LineAudio.FileName(Thirty) + ".mp3"], Directory.GetFileSystemEntries(Path.Combine(Courses, Sky, LineAudio.Folder, Mine)).Select(Path.GetFileName));
        Assert.False(Directory.Exists(Path.Combine(Courses, First, LineAudio.Folder)));
        Assert.False(Directory.Exists(Path.Combine(Courses, First, LineAudio.FallbackFolder)));

        // A voice recorded later is heard at once, before what Piper made of the same line.
        Carry(Sky, "voice/" + Mine, Level, "recorded later");
        Assert.Equal(("recorded later", "course:mine"), await HeardAsync(school, Level, Sky, Mine));

        // A second go has nothing to do, and what had a sound keeps it.
        await school.Http.PostAsync($"/api/courses/{Sky}/voice/piper", null);
        Assert.Equal(0, (await VoicedAsync(school)).GetProperty("total").GetInt32());
        Assert.Equal(("pack piper", "fallback"), await HeardAsync(school, Ten, Sky));
        Assert.Equal(("my own Thirty", "course:mine"), await HeardAsync(school, Thirty, Sky, Mine));
    }

    [Fact]
    public async Task Voicing_can_be_stopped_and_keeps_what_it_made()
    {
        if (OperatingSystem.IsWindows()) return;

        // A Piper that takes its time over every line.
        await using var school = await SchoolAsync(StandInPiper("sleep 0.2"));

        await school.Http.PostAsync($"/api/courses/{Sky}/voice/piper", null);
        var second = await school.Http.PostAsync($"/api/courses/{First}/voice/piper", null);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Contains("already", await ErrorAsync(second), StringComparison.Ordinal);
        await TestSchool.UntilAsync(async () => (await school.Http.GetFromJsonAsync<JsonElement>("/api/voicing")).GetProperty("done").GetInt32() > 0);
        await school.Http.DeleteAsync("/api/voicing");
        var state = await VoicedAsync(school);

        Assert.StartsWith("Stopped after", state.GetProperty("message").GetString(), StringComparison.Ordinal);
        var made = state.GetProperty("done").GetInt32();
        Assert.InRange(made, 1, state.GetProperty("total").GetInt32() - 1);
        Assert.Equal(made, Directory.GetFiles(Path.Combine(Courses, Sky, LineAudio.FallbackFolder), "*.mp3").Length);
    }

    [Fact]
    public async Task A_piper_that_fails_ends_the_voicing_with_what_it_said()
    {
        if (OperatingSystem.IsWindows()) return;

        await using var school = await SchoolAsync(StandInPiper("echo 'the voice is broken' >&2; exit 3"));

        await school.Http.PostAsync($"/api/courses/{Sky}/voice/piper", null);
        var state = await VoicedAsync(school);

        Assert.True(state.GetProperty("failed").GetBoolean());
        Assert.Contains("the voice is broken", state.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(Courses, Sky, LineAudio.FallbackFolder)) && Directory.GetFiles(Path.Combine(Courses, Sky, LineAudio.FallbackFolder)).Length > 0);
    }

    [Fact]
    public async Task A_line_nothing_has_is_spoken_by_piper_now_where_this_computer_has_it()
    {
        if (OperatingSystem.IsWindows()) return;

        // The stand-in takes one line on its input and the file to write as an option, as the real one does for one line.
        var settings = StandInPiper();
        File.WriteAllText(settings["Speech:PiperPath"]!, "#!/bin/sh\nwhile [ $# -gt 0 ]; do if [ \"$1\" = \"--output_file\" ]; then file=\"$2\"; fi; shift; done\nread -r line\nprintf 'RIFF live: %s' \"$line\" > \"$file\"\n");
        await using var school = await SchoolAsync(settings);

        var response = await school.Http.GetAsync(Speech(Ten, Sky));

        Assert.Equal("audio/wav", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("piper", response.Headers.GetValues(SchoolEndpoints.SourceHeader).Single());
        Assert.Equal("RIFF live: " + Ten, await response.Content.ReadAsStringAsync());
        Assert.Equal("piper", Kind((await LinesAsync(school, Sky))[Ten]));
        // Nothing of it is written into the course.
        Assert.False(Directory.Exists(Path.Combine(Courses, Sky, "voice")));
    }
}
