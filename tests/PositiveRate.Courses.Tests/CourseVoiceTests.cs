using System.Text;
using Xunit;

namespace PositiveRate.Courses.Tests;

/// <summary>A course's two voice folders, the lines it may have a voice for, and what is and is not an mp3.</summary>
public sealed class CourseVoiceTests : IDisposable
{
    private const string Ten = "Maintain straight and level for ten seconds.";
    private const string Thirty = "Maintain straight and level for thirty seconds. Eyes outside, with only a glance at the instruments.";
    private const string Establish = "Establish straight and level flight.";
    private static readonly HashSet<string> Engine = ["Not passed. Once more.", "Again."];

    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-course-voice-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    /// <summary>A copy of the three-line course in the test's folder: each test adds its own voice.</summary>
    private string Course(string name = "one")
    {
        var from = Checkout.ThreeLinesFolder;
        var folder = Path.Combine(_root, name, "test");
        foreach (var file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(folder, Path.GetRelativePath(from, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        return folder;
    }

    private static byte[] Mp3(string said) => [0xFF, 0xFB, 0x90, 0x00, .. Encoding.UTF8.GetBytes(said)];

    /// <summary>Bytes that begin as Opus in an Ogg file does (the first page, with the Opus header as its one packet) and then say who made them.</summary>
    private static byte[] Opus(string said) => [.. "OggS"u8, 0, 2, .. new byte[20], 1, 19, .. "OpusHead"u8, 1, 1, .. new byte[9], .. Encoding.UTF8.GetBytes(said)];

    [Fact]
    public void A_voice_archive_writes_only_plain_names_whatever_system_reads_them()
    {
        var line = LineAudio.FileName(Ten);
        var names = new HashSet<string> { line };
        var into = Path.Combine(_root, "unpacked", "voice");
        // Made on Unix, where a backslash and a colon are letters of a name; on Windows they would name a folder and a drive.
        using var archive = RawZip.Write(
            new RawEntry(line + ".mp3", Mp3("plain"), 3 << 8, 0),
            new RawEntry(@"..\" + line + ".mp3", Mp3("above"), 3 << 8, 0),
            new RawEntry(@"\\server\share\" + line + ".mp3", Mp3("elsewhere"), 3 << 8, 0),
            new RawEntry("C:" + line + ".mp3", Mp3("drive"), 3 << 8, 0));

        Assert.Equal(1, VoiceArchive.Unpack(archive, into, names));

        Assert.Equal([line + ".mp3"], Directory.GetFiles(Path.Combine(_root, "unpacked"), "*", SearchOption.AllDirectories).Select(Path.GetFileName));
        Assert.Equal(Mp3("plain"), File.ReadAllBytes(Path.Combine(into, line + ".mp3")));
    }

    private static string Put(string course, string folder, string name, byte[] bytes)
    {
        Directory.CreateDirectory(Path.Combine(course, folder));
        var file = Path.Combine(course, folder, name);
        File.WriteAllBytes(file, bytes);
        return file;
    }

    [Fact]
    public void A_course_has_its_voices_each_in_a_folder_and_its_fallback_audio_in_another()
    {
        var folder = Course();
        var name = LineAudio.FileName(Ten);
        var us = Put(folder, "voice/us", name + ".mp3", Mp3("us"));
        var uk = Put(folder, "voice/uk", name + ".mp3", Mp3("uk"));
        var fallback = Put(folder, "voice-fallback", name + ".mp3", Mp3("fallback"));
        Put(folder, "voice/uk", "pack.json", """{ "label": "British" }"""u8.ToArray());
        Put(folder, "voice/us", "notes.mp3", Mp3("stray"));
        // Audio lying in the voice folder itself is nobody's voice, and a folder that can't name a voice is none.
        Put(folder, "voice", name + ".mp3", Mp3("loose"));
        Put(folder, "voice/Not A Voice", name + ".mp3", Mp3("badly named"));
        var course = new CoursePackage(folder);

        Assert.Equal([new CourseVoiceInfo("uk", "British"), new CourseVoiceInfo("us", "us")], course.Voices);
        Assert.Equal(us, course.Audio("us", name));
        Assert.Equal(uk, course.Audio("uk", name));
        Assert.Equal(fallback, course.FallbackAudio(name));
        Assert.Null(course.Audio("us", LineAudio.FileName(Thirty)));
        Assert.Null(course.FallbackAudio(LineAudio.FileName(Thirty)));
        Assert.Null(course.Audio(null, name));
        Assert.Null(course.Audio("fr", name));
        // Only a voice's plain name and a name a line can have are ever looked for: nothing else in the folder, and nothing outside it, is reached.
        Assert.Null(course.Audio("us", "notes"));
        Assert.Null(course.Audio("us", "../manifest.json"));
        Assert.Null(course.Audio("..", name));
        Assert.Null(course.Audio("Not A Voice", name));
        Assert.Null(course.Audio("../voice-fallback", name));
        Assert.Null(course.FallbackAudio("../voice/us/" + name));
    }

    [Theory]
    [InlineData("us", true)]
    [InlineData("my-voice-2", true)]
    [InlineData("", false)]
    [InlineData("US", false)]
    [InlineData("..", false)]
    [InlineData("a/b", false)]
    [InlineData("a b", false)]
    [InlineData("abcdefghijklmnopqrstuvwxyz0123456", false)]
    public void A_voice_is_named_plainly(string id, bool right) => Assert.Equal(right, CourseVoices.IsId(id));

    [Theory]
    [InlineData("""{ "label": "American" }""", "American")]
    [InlineData("""{ "label": "  " }""", null)]
    [InlineData("""{ "label": 5 }""", null)]
    [InlineData("""{ "voice": { "name": "Chris" } }""", null)]
    [InlineData("not json", null)]
    [InlineData("""{ "label": "A name far too long to be shown beside a choice of voices" }""", null)]
    public void A_voice_may_say_what_it_is_called(string manifest, string? label)
    {
        var folder = Course();
        Put(folder, "voice/us", "pack.json", Encoding.UTF8.GetBytes(manifest));

        Assert.Equal(label, CourseVoices.Label(Path.Combine(folder, "voice", "us")));
    }

    [Fact]
    public void The_lines_of_a_course_are_its_prompts_and_the_schools_lines()
    {
        var course = new CoursePackage(Course());

        var lines = CourseLines.Of(course, Engine);

        Assert.Equal(
        [
            new CourseLine("Again.", true), new CourseLine(Establish, false), new CourseLine(Ten, false),
            new CourseLine(Thirty, false), new CourseLine("Not passed. Once more.", true),
        ], lines);
        Assert.Equal(LineAudio.FileName(Ten), lines[2].File);
        Assert.Equal(5, CourseLines.Names(course, Engine).Count);
    }

    [Theory]
    [InlineData(new byte[] { 0xFF, 0xFB, 0x90, 0x00 }, true)] // MPEG-1 layer III, 128 kbit/s, 44.1 kHz
    [InlineData(new byte[] { 0xFF, 0xF3, 0x44, 0xC4 }, true)] // MPEG-2 layer III, as lame writes at 22 kHz
    [InlineData(new byte[] { (byte)'I', (byte)'D', (byte)'3', 4 }, true)]
    [InlineData(new byte[] { (byte)'R', (byte)'I', (byte)'F', (byte)'F' }, false)]
    [InlineData(new byte[] { (byte)'O', (byte)'g', (byte)'g', (byte)'S' }, false)]
    [InlineData(new byte[] { 0xFF, 0xFD, 0x90, 0x00 }, false)] // layer II
    [InlineData(new byte[] { 0xFF, 0xFB, 0xF0, 0x00 }, false)] // no such bit rate
    [InlineData(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, false)] // a JPEG picture
    [InlineData(new byte[] { 0xFF, 0xFB }, false)]
    [InlineData(new byte[0], false)]
    public void An_mp3_is_told_by_its_first_bytes(byte[] head, bool mp3) => Assert.Equal(mp3, LineAudio.LooksLikeMp3(head));

    [Fact]
    public void An_opus_file_is_told_by_its_first_page()
    {
        Assert.True(LineAudio.LooksLikeOpus(Opus("")));
        Assert.False(LineAudio.LooksLikeOpus(Opus("").AsSpan(0, LineAudio.HeadLength - 1)));
        // An Ogg file of another codec, an mp3, nothing.
        Assert.False(LineAudio.LooksLikeOpus([.. "OggS"u8, 0, 2, .. new byte[20], 1, 30, 1, .. "vorbis"u8, .. new byte[20]]));
        Assert.False(LineAudio.LooksLikeOpus(Mp3("an mp3 that is long enough to be looked at whole")));
        Assert.False(LineAudio.LooksLikeOpus([]));
        Assert.True(LineAudio.LooksRight("A.opus", Opus("")));
        Assert.False(LineAudio.LooksRight("A.opus", Mp3("an mp3 under the name of an Opus file, long enough")));
        Assert.False(LineAudio.LooksRight("A.mp3", Opus("")));
        Assert.Equal("audio/ogg; codecs=opus", LineAudio.ContentType("/a/B.opus"));
        Assert.Equal("audio/mpeg", LineAudio.ContentType("/a/B.mp3"));
        Assert.Equal("audio/wav", LineAudio.ContentType("/a/B.wav"));
    }

    [Fact]
    public void A_line_can_be_an_opus_file_and_where_both_lie_the_mp3_is_played()
    {
        var folder = Course();
        var name = LineAudio.FileName(Ten);
        var opus = Put(folder, "voice/us", name + ".opus", Opus("us"));
        var fallback = Put(folder, "voice-fallback", name + ".opus", Opus("fallback"));
        var course = new CoursePackage(folder);
        var names = CourseLines.Names(course, Engine);

        Assert.Equal(opus, course.Audio("us", name));
        Assert.Equal(fallback, course.FallbackAudio(name));
        Assert.Equal((null, 0, 1, 1), Checked(CourseVoiceFolder.Check(folder, names)));

        // What a person or Piper puts beside it is heard in its place.
        var mp3 = Put(folder, "voice/us", name + ".mp3", Mp3("a later take"));
        Assert.Equal(mp3, course.Audio("us", name));
        Assert.Equal((null, 0, 2, 1), Checked(CourseVoiceFolder.Check(folder, names)));

        // A file is the kind its name says, or the folder is wrong.
        Put(folder, "voice/us", LineAudio.FileName(Thirty) + ".opus", Mp3("an mp3 under the name of an Opus file, long enough"));
        Assert.Contains("voice/us/" + LineAudio.FileName(Thirty) + ".opus is not an Opus file", CourseVoiceFolder.Check(folder, names).Wrong, StringComparison.Ordinal);

        static (string?, int, int, int) Checked(VoiceFolderCheck check) => (check.Wrong, check.Strays.Count, check.Lines, check.Opus);
    }

    [Fact]
    public void A_line_the_next_version_says_as_an_opus_file_is_not_carried_over_it()
    {
        var old = Course("old");
        var next = Course("new");
        var names = CourseLines.Names(new CoursePackage(next), Engine);
        Put(old, "voice/us", LineAudio.FileName(Ten) + ".mp3", Mp3("the earlier Ten"));
        Put(old, "voice/us", LineAudio.FileName(Thirty) + ".opus", Opus("the earlier Thirty"));
        Put(next, "voice/us", LineAudio.FileName(Ten) + ".opus", Opus("the new Ten"));

        Assert.Equal(1, CourseVoiceFolder.CarryOver(old, next, names));

        Assert.Equal(new[] { LineAudio.FileName(Ten) + ".opus", LineAudio.FileName(Thirty) + ".opus" }.Order(StringComparer.Ordinal),
            Directory.GetFiles(Path.Combine(next, "voice", "us")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
        Assert.Equal(Opus("the earlier Thirty"), File.ReadAllBytes(Path.Combine(next, "voice", "us", LineAudio.FileName(Thirty) + ".opus")));
    }

    [Theory]
    [InlineData("DCE0AEEF5C5E491AA99FEAADB2F5DE5F", true)]
    [InlineData("dce0aeef5c5e491aa99feaadb2f5de5f", false)]
    [InlineData("DCE0AEEF5C5E491AA99FEAADB2F5DE5", false)]
    [InlineData("DCE0AEEF5C5E491AA99FEAADB2F5DE5G", false)]
    [InlineData("../../../../../../../etc/passwd0", false)]
    public void A_lines_audio_has_one_kind_of_name(string name, bool right) => Assert.Equal(right, LineAudio.IsName(name));

    [Fact]
    public void A_voice_folder_is_checked_for_what_is_wrong_and_for_what_names_no_line()
    {
        var folder = Course();
        var names = CourseLines.Names(new CoursePackage(folder), Engine);
        Assert.Equal((null, 0, 0), (CourseVoiceFolder.Check(folder, names).Wrong, CourseVoiceFolder.Check(folder, names).Strays.Count, CourseVoiceFolder.Check(folder, names).Lines));

        Put(folder, "voice/us", LineAudio.FileName(Ten) + ".mp3", Mp3("good"));
        Put(folder, "voice/us", LineAudio.FileName("Again.") + ".mp3", Mp3("the school's line, in the course's voice"));
        Put(folder, "voice/uk", LineAudio.FileName(Ten) + ".mp3", Mp3("good too"));
        Put(folder, "voice/us", "pack.json", "{}"u8.ToArray());
        Put(folder, "voice/us", LineAudio.FileName("Said once.") + ".mp3", Mp3("stale"));
        Put(folder, "voice/us", LineAudio.FileName(Thirty) + ".wav", Mp3("wrong ending"));
        Put(folder, "voice/us", ".DS_Store", [1]);
        Put(folder, "voice/us", "._" + LineAudio.FileName(Ten) + ".tmp", [1]);
        Put(folder, "voice", ".DS_Store", [1]);
        Put(folder, "voice", LineAudio.FileName(Ten) + ".mp3", Mp3("loose: no voice's"));
        Directory.CreateDirectory(Path.Combine(folder, "voice", "us", "takes"));
        Directory.CreateDirectory(Path.Combine(folder, "voice", "Bad Name"));

        var check = CourseVoiceFolder.Check(folder, names);

        Assert.Null(check.Wrong);
        Assert.Equal(3, check.Lines);
        Assert.Equal(
            new[] { "Bad Name", LineAudio.FileName(Ten) + ".mp3", "us/" + LineAudio.FileName("Said once.") + ".mp3", "us/" + LineAudio.FileName(Thirty) + ".wav", "us/takes" }.Order(StringComparer.Ordinal),
            check.Strays.Order(StringComparer.Ordinal));

        Put(folder, "voice/uk", LineAudio.FileName(Establish) + ".mp3", "RIFF....WAVE"u8.ToArray());
        Assert.Contains("voice/uk/" + LineAudio.FileName(Establish) + ".mp3 is not an mp3 file", CourseVoiceFolder.Check(folder, names).Wrong, StringComparison.Ordinal);
        Put(folder, "voice/uk", LineAudio.FileName(Establish) + ".mp3", [.. Mp3(""), .. new byte[LineAudio.MaxBytes]]);
        Assert.Contains("larger than 2 MB", CourseVoiceFolder.Check(folder, names).Wrong, StringComparison.Ordinal);
    }

    [Fact]
    public void Voices_are_carried_into_the_next_version_for_the_lines_it_still_says_and_does_not_voice_itself()
    {
        var old = Course("old");
        var next = Course("new");
        var names = CourseLines.Names(new CoursePackage(next), Engine);
        Put(old, "voice/mine", LineAudio.FileName(Ten) + ".mp3", Mp3("the student's Ten"));
        Put(old, "voice/mine", LineAudio.FileName(Thirty) + ".mp3", Mp3("the student's Thirty"));
        Put(old, "voice/mine", LineAudio.FileName("Said once.") + ".mp3", Mp3("stale"));
        Put(old, "voice/mine", "notes.txt", [1]);
        Put(old, "voice/mine", "pack.json", """{ "label": "Mine" }"""u8.ToArray());
        Put(old, "voice/other", LineAudio.FileName(Ten) + ".mp3", Mp3("another voice's Ten"));
        Put(old, "voice/stale", LineAudio.FileName("Said once.") + ".mp3", Mp3("a voice with nothing left to say"));
        Put(old, "voice-fallback", LineAudio.FileName(Establish) + ".mp3", Mp3("old fallback"));
        Put(next, "voice/mine", LineAudio.FileName(Thirty) + ".mp3", Mp3("the author's Thirty"));

        var carried = CourseVoiceFolder.CarryOver(old, next, names);

        Assert.Equal(2, carried);
        Assert.Equal(Mp3("the student's Ten"), File.ReadAllBytes(Path.Combine(next, "voice", "mine", LineAudio.FileName(Ten) + ".mp3")));
        Assert.Equal(Mp3("the author's Thirty"), File.ReadAllBytes(Path.Combine(next, "voice", "mine", LineAudio.FileName(Thirty) + ".mp3")));
        Assert.Equal(Mp3("another voice's Ten"), File.ReadAllBytes(Path.Combine(next, "voice", "other", LineAudio.FileName(Ten) + ".mp3")));
        Assert.Equal(3, Directory.GetFiles(Path.Combine(next, "voice", "mine")).Length);
        Assert.Equal([new CourseVoiceInfo("mine", "Mine"), new CourseVoiceInfo("other", "other")], CourseVoices.In(next));
        // Fallback audio is the publisher's, never carried: the new version brings its own.
        Assert.False(Directory.Exists(Path.Combine(next, "voice-fallback")));
        // Nothing is taken from the earlier version: it stays whole where it is kept.
        Assert.Equal(5, Directory.GetFiles(Path.Combine(old, "voice", "mine")).Length);
        Assert.Equal(0, CourseVoiceFolder.CarryOver(Course("bare"), next, names));
    }
}
