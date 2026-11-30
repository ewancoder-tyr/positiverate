using System.Security.Cryptography;
using Xunit;

namespace PositiveRate.Publishing.Tests;

/// <summary>Publishing from start to finish, with a speaker that speaks nothing: what gets into the catalog, and every way it does not.</summary>
public sealed class CoursePublisherTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 22, 10, 0, 0, TimeSpan.Zero);

    private readonly Scratch _scratch = new();
    private readonly FakeSpeaker _speaker = new();

    public void Dispose() => _scratch.Dispose();

    private CatalogFolder Catalog => new(_scratch.In("catalog"));

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private CoursePublisher Publisher(ILineSpeaker? speaker = null, PublishLimits? limits = null) =>
        new(Catalog, new VoiceCache(_scratch.In("cache"), speaker ?? _speaker), new PublisherSettings(_scratch.In("work"), Scratch.EngineLines, new FixedClock(), limits));

    private Task<PublishResult> Publish(string source, bool official = false) => Publisher().PublishAsync(source, official, CancellationToken.None);

    /// <summary>The published archive, taken in as a school takes it.</summary>
    private CoursePackage Installed(CatalogEntry entry)
    {
        var unpacked = CourseArchive.Unpack(Path.Combine(Catalog.Folder, entry.Url), _scratch.In("school-" + Guid.NewGuid().ToString("N")));
        Assert.Null(unpacked.Problem);
        return CourseReader.Read(unpacked.Folder!).Course!;
    }

    [Fact]
    public async Task A_course_folder_is_published_with_its_audio_and_listed()
    {
        var result = await Publish(_scratch.Course("sky"));

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        Assert.Equal(new Voicing(3, 3, "fake-voice"), result.Voice);
        var entry = Assert.Single(Catalog.Read().Courses);
        Assert.Equal(result.Entry, entry);
        // The package holds fallback audio, which only a school of course format 2 plays: it is listed as such, whatever the manifest says.
        Assert.Equal(("sky", 1, CourseFormat.FallbackVoice, "Test", "Positive Rate", "C172"), (entry.Id, entry.Version, entry.Format, entry.Title, entry.Author, entry.Aircraft));
        Assert.Equal((1, 2, false, "sky-1.zip", Now), (entry.Stages, entry.Lessons, entry.Official, entry.Url, entry.PublishedAt));

        var archive = Path.Combine(Catalog.Folder, "sky-1.zip");
        Assert.Equal(new FileInfo(archive).Length, entry.Size);
        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(archive))), entry.Sha256);

        var course = Installed(entry);
        foreach (var line in new[] { Scratch.Ten, Scratch.Thirty, Scratch.Establish })
            Assert.Equal(_speaker.Audio(line), File.ReadAllText(course.FallbackAudio(LineAudio.FileName(line))!));
        Assert.Equal(3, Directory.GetFiles(Path.Combine(course.Folder, LineAudio.FallbackFolder)).Length);
        // What the publisher speaks is fallback audio, asked after the chosen voice: nothing of it is a voice of the course.
        Assert.False(Directory.Exists(Path.Combine(course.Folder, LineAudio.Folder)));
    }

    [Fact]
    public async Task An_archive_is_published_as_a_folder_is_and_official_when_said_so()
    {
        var result = await Publish(_scratch.Zipped(_scratch.Course("sky")), official: true);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        Assert.True(Catalog.Read().Latest("sky")!.Official);
        Assert.Equal(3, Directory.GetFiles(Path.Combine(Installed(result.Entry!).Folder, LineAudio.FallbackFolder)).Length);
    }

    /// <summary>The first bytes of an mp3 frame, and something after them.</summary>
    private static byte[] Mp3(string said) => [0xFF, 0xFB, 0x90, 0x00, .. System.Text.Encoding.UTF8.GetBytes(said)];

    /// <summary>Has a course name its voice "us" as the one it comes with, so a published archive of it holds that voice whole.</summary>
    private static void ComesWithItsVoice(string course)
    {
        var manifest = Path.Combine(course, "manifest.json");
        var text = File.ReadAllText(manifest);
        File.WriteAllText(manifest, text[..text.IndexOf('{', StringComparison.Ordinal)] + "{ \"defaultVoice\": \"us\"," + text[(text.IndexOf('{', StringComparison.Ordinal) + 1)..]);
    }

    private static string OwnVoice(string course, string line)
    {
        Directory.CreateDirectory(Path.Combine(course, LineAudio.Folder, "us"));
        return Path.Combine(course, LineAudio.Folder, "us", LineAudio.FileName(line) + LineAudio.Extension);
    }

    [Fact]
    public async Task A_course_comes_with_its_default_voice_alone_and_every_other_voice_is_an_archive_of_its_own_with_a_sample_of_each_in_the_course()
    {
        var source = _scratch.Course("sky");
        Directory.CreateDirectory(Path.Combine(source, LineAudio.Folder));
        ComesWithItsVoice(source);
        string Voice(string id, string line, string said)
        {
            Directory.CreateDirectory(Path.Combine(source, LineAudio.Folder, id));
            var file = Path.Combine(source, LineAudio.Folder, id, LineAudio.FileName(line) + ".mp3");
            File.WriteAllBytes(file, Mp3(said));
            return file;
        }

        // Three voices. All say Ten and Thirty; "uk" says a third line that the others do not, which is therefore no sample.
        Voice("us", Scratch.Ten, "us Ten");
        Voice("us", Scratch.Thirty, "us Thirty");
        Voice("uk", Scratch.Ten, "uk Ten");
        Voice("uk", Scratch.Thirty, "uk Thirty");
        Voice("uk", Scratch.Establish, "uk Establish");
        Voice("gruff", Scratch.Ten, "gruff Ten");
        Voice("gruff", Scratch.Thirty, "gruff Thirty");
        File.WriteAllText(Path.Combine(source, LineAudio.Folder, "uk", "pack.json"), """{ "label": "British" }""");
        // What an author sent as samples is thrown away: they are cut here.
        Directory.CreateDirectory(Path.Combine(source, VoiceSamples.Folder, "uk"));
        File.WriteAllBytes(Path.Combine(source, VoiceSamples.Folder, "uk", LineAudio.FileName(Scratch.Establish) + ".mp3"), Mp3("the author's own sample"));

        var result = await Publish(source);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        var entry = result.Entry!;
        Assert.Equal((CourseFormat.VoiceSamples, "us"), (entry.Format, entry.DefaultVoice));
        Assert.Equal([("gruff", "gruff", 2), ("uk", "British", 3)], entry.Voices!.Select(voice => (voice.Id, voice.Label, voice.Lines)));

        // The course holds its default voice whole, no other, and of all three the same line: the longest every one of them says.
        var course = Installed(entry);
        Assert.Equal(["us"], course.Voices.Select(voice => voice.Id));
        Assert.Equal(Mp3("us Thirty"), File.ReadAllBytes(course.Audio("us", LineAudio.FileName(Scratch.Thirty))!));
        var shared = new[] { Scratch.Ten, Scratch.Thirty }.OrderByDescending(line => line.Length).ThenBy(line => line, StringComparer.Ordinal).First();
        var samples = VoiceSamples.In(course.Folder);
        Assert.Equal(["gruff", "uk", "us"], samples.Select(sample => sample.VoiceId));
        Assert.All(samples, sample => Assert.Equal(LineAudio.FileName(shared) + ".mp3", Path.GetFileName(sample.File)));
        Assert.Equal(Mp3(shared == Scratch.Ten ? "uk Ten" : "uk Thirty"), File.ReadAllBytes(samples[1].File));
        Assert.Equal(("British", 3), (samples[1].Label, samples[1].Lines));
        Assert.Equal(entry.Voices![1].Size, samples[1].Size);

        // Each other voice is a file beside the course's, with the checksum the index lists, that unpacks to the voice.
        var archive = Path.Combine(Catalog.Folder, entry.Voices![1].Url);
        Assert.Equal(VoiceArchive.Name("sky", 1, "uk"), entry.Voices![1].Url);
        Assert.Equal((entry.Voices![1].Size, entry.Voices![1].Sha256), (new FileInfo(archive).Length, PublishedArchive.Sha256(archive)));
        var into = _scratch.In("voice-" + Guid.NewGuid().ToString("N"));
        using (var file = File.OpenRead(archive)) Assert.Equal(3, VoiceArchive.Unpack(file, into, CourseLines.Names(course, Scratch.EngineLines)));
        Assert.Equal(Mp3("uk Establish"), File.ReadAllBytes(Path.Combine(into, LineAudio.FileName(Scratch.Establish) + ".mp3")));
        Assert.True(File.Exists(Path.Combine(into, "pack.json")));

        // The author's folder is not changed, and taking the version out of the catalog takes its voices out too.
        Assert.True(Directory.Exists(Path.Combine(source, LineAudio.Folder, "uk")));
        Assert.True(Catalog.Remove("sky", 1));
        Assert.Empty(Directory.GetFiles(Catalog.Folder, "*.zip"));
    }

    [Fact]
    public async Task A_course_that_names_no_default_voice_comes_with_none_and_one_that_names_a_voice_it_lacks_is_refused()
    {
        var source = _scratch.Course("sky");
        Directory.CreateDirectory(Path.Combine(source, LineAudio.Folder, "uk"));
        File.WriteAllBytes(Path.Combine(source, LineAudio.Folder, "uk", LineAudio.FileName(Scratch.Ten) + ".mp3"), Mp3("uk Ten"));

        var result = await Publish(source);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        Assert.Null(result.Entry!.DefaultVoice);
        Assert.Equal(["uk"], result.Entry!.Voices!.Select(voice => voice.Id));
        var course = Installed(result.Entry!);
        Assert.Empty(course.Voices);
        Assert.False(Directory.Exists(Path.Combine(course.Folder, LineAudio.Folder)));
        Assert.Equal(["uk"], VoiceSamples.In(course.Folder).Select(sample => sample.VoiceId));
        // The fallback audio says every line, so the course is never silent.
        Assert.NotNull(course.FallbackAudio(LineAudio.FileName(Scratch.Ten)));

        var other = _scratch.Course("sea");
        ComesWithItsVoice(other);
        var refused = await Publish(other);
        Assert.Equal(PublishOutcome.Refused, refused.Outcome);
        Assert.Contains("names 'us' as the default voice", refused.Message, StringComparison.Ordinal);
    }

    /// <summary>An encoder that writes a file beginning as Opus in Ogg does, followed by the mp3 it was made of, and counts what it encoded.</summary>
    private sealed class FakeOpus : IOpusEncoder
    {
        public int Encoded;

        public string Name => "fake-opus";

        public Task EncodeAsync(string mp3, string opus, CancellationToken ct)
        {
            Interlocked.Increment(ref Encoded);
            File.WriteAllBytes(opus, [.. "OggS"u8, 0, 2, .. new byte[20], 1, 19, .. "OpusHead"u8, 1, 1, .. new byte[9], .. File.ReadAllBytes(mp3)]);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task A_catalog_that_carries_opus_packs_the_voices_and_the_fallback_audio_as_opus_and_encodes_each_line_once()
    {
        var source = _scratch.Course("sky");
        Directory.CreateDirectory(Path.Combine(source, LineAudio.Folder));
        ComesWithItsVoice(source);
        File.WriteAllBytes(OwnVoice(source, Scratch.Ten), Mp3("the author's own"));
        var encoder = new FakeOpus();
        CoursePublisher Opus() => new(Catalog, new VoiceCache(_scratch.In("cache"), _speaker),
            new PublisherSettings(_scratch.In("work"), Scratch.EngineLines, new FixedClock(), Opus: new OpusLines(_scratch.In("cache"), encoder)));

        var result = await Opus().PublishAsync(source, false, CancellationToken.None);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        // The voice's one line and the three of the fallback audio; listed for the schools that play Opus.
        Assert.Equal(4, encoder.Encoded);
        Assert.Equal(CourseFormat.VoiceSamples, result.Entry!.Format);
        var course = Installed(result.Entry!);
        var own = course.Audio("us", LineAudio.FileName(Scratch.Ten))!;
        Assert.EndsWith(".opus", own, StringComparison.Ordinal);
        Assert.True(File.ReadAllBytes(own).AsSpan().EndsWith(Mp3("the author's own")));
        Assert.EndsWith(".opus", course.FallbackAudio(LineAudio.FileName(Scratch.Thirty))!, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFiles(course.Folder, "*.mp3", SearchOption.AllDirectories));
        // The author's folder is not changed.
        Assert.True(File.Exists(OwnVoice(source, Scratch.Ten)));

        // The next version encodes only what it has not encoded before: nothing, here.
        var manifest = Path.Combine(source, "manifest.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"version\": 1", "\"version\": 2", StringComparison.Ordinal));
        Assert.Equal(PublishOutcome.Published, (await Opus().PublishAsync(source, false, CancellationToken.None)).Outcome);
        Assert.Equal(4, encoder.Encoded);
    }

    [Fact]
    public async Task The_courses_voices_are_kept_and_every_line_gets_fallback_audio()
    {
        var source = _scratch.Course("sky");
        Directory.CreateDirectory(Path.Combine(source, LineAudio.Folder));
        ComesWithItsVoice(source);
        File.WriteAllBytes(OwnVoice(source, Scratch.Ten), Mp3("the author's own"));
        // The school's own line, in the course's voice: it is the course's to voice though not the course's to bring.
        File.WriteAllBytes(OwnVoice(source, Scratch.Passed), Mp3("the author's Passed"));
        // A Mac's leftover beside it is passed over, as everywhere.
        File.WriteAllText(Path.Combine(source, LineAudio.Folder, ".DS_Store"), "finder");

        var result = await Publish(source);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        Assert.Equal((2, 0), (result.OwnVoice, result.Dropped));
        // Three lines need fallback audio, the one the author voiced among them: a student may choose no voice, or another.
        Assert.Equal(new Voicing(3, 3, "fake-voice"), result.Voice);
        Assert.Equal(CourseFormat.VoiceSamples, result.Entry!.Format);
        var course = Installed(result.Entry!);
        Assert.Equal(Mp3("the author's own"), File.ReadAllBytes(course.Audio("us", LineAudio.FileName(Scratch.Ten))!));
        Assert.Equal(Mp3("the author's Passed"), File.ReadAllBytes(course.Audio("us", LineAudio.FileName(Scratch.Passed))!));
        Assert.Equal(_speaker.Audio(Scratch.Ten), File.ReadAllText(course.FallbackAudio(LineAudio.FileName(Scratch.Ten))!));
        Assert.Equal(_speaker.Audio(Scratch.Thirty), File.ReadAllText(course.FallbackAudio(LineAudio.FileName(Scratch.Thirty))!));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(course.Folder, LineAudio.Folder, "us")).Length);
    }

    [Fact]
    public async Task What_names_no_line_of_the_course_is_left_out_of_its_voice_folder_and_said_so()
    {
        var source = _scratch.Course("sky");
        Directory.CreateDirectory(Path.Combine(source, LineAudio.Folder, "drafts"));
        ComesWithItsVoice(source);
        File.WriteAllBytes(OwnVoice(source, Scratch.Ten), Mp3("kept"));
        File.WriteAllBytes(OwnVoice(source, "A line the course said once."), Mp3("stale"));
        File.WriteAllText(Path.Combine(source, LineAudio.Folder, "anything.exe"), "not audio");
        File.WriteAllText(Path.Combine(source, LineAudio.Folder, "drafts", "take-1.mp3"), "a draft");

        var result = await Publish(source);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        Assert.Equal((1, 3), (result.OwnVoice, result.Dropped));
        var course = Installed(result.Entry!);
        Assert.Equal(["us"], Directory.GetFileSystemEntries(Path.Combine(course.Folder, LineAudio.Folder)).Select(Path.GetFileName));
        Assert.Equal([LineAudio.FileName(Scratch.Ten) + ".mp3"], Directory.GetFileSystemEntries(Path.Combine(course.Folder, LineAudio.Folder, "us")).Select(Path.GetFileName));
        // The author's own folder is never changed.
        Assert.True(File.Exists(Path.Combine(source, LineAudio.Folder, "anything.exe")));
    }

    [Theory]
    [InlineData("text", "is not an mp3 file")]
    [InlineData("wav", "is not an mp3 file")]
    [InlineData("large", "is larger than 2 MB")]
    public async Task Own_voice_that_is_not_an_mp3_or_too_large_refuses_the_course(string kind, string reason)
    {
        var source = _scratch.Course("sky");
        Directory.CreateDirectory(Path.Combine(source, LineAudio.Folder));
        ComesWithItsVoice(source);
        File.WriteAllBytes(OwnVoice(source, Scratch.Ten), kind switch
        {
            "text" => "just words"u8.ToArray(),
            "wav" => [.. "RIFF"u8, 0, 0, 0, 0, .. "WAVEfmt "u8],
            _ => [.. Mp3(""), .. new byte[LineAudio.MaxBytes]],
        });

        var result = await Publish(source);

        Assert.Equal(PublishOutcome.Refused, result.Outcome);
        Assert.Contains(reason, result.Message, StringComparison.Ordinal);
        Assert.Contains(LineAudio.FileName(Scratch.Ten), result.Message, StringComparison.Ordinal);
        Assert.Empty(Catalog.Read().Courses);
    }

    [Fact]
    public async Task Fallback_audio_the_author_sent_is_thrown_away_and_made_again()
    {
        var source = _scratch.Course("sky");
        Directory.CreateDirectory(Path.Combine(source, LineAudio.FallbackFolder));
        File.WriteAllText(Path.Combine(source, LineAudio.FallbackFolder, LineAudio.FileName(Scratch.Ten) + ".mp3"), "the author's own");
        File.WriteAllText(Path.Combine(source, LineAudio.FallbackFolder, "anything.exe"), "not audio");

        var result = await Publish(source);

        var course = Installed(result.Entry!);
        Assert.Equal(_speaker.Audio(Scratch.Ten), File.ReadAllText(course.FallbackAudio(LineAudio.FileName(Scratch.Ten))!));
        Assert.Equal(3, Directory.GetFiles(Path.Combine(course.Folder, LineAudio.FallbackFolder)).Length);
        Assert.True(File.Exists(Path.Combine(source, LineAudio.FallbackFolder, "anything.exe")));
    }

    [Fact]
    public async Task A_course_whose_voice_says_every_line_still_gets_fallback_audio_and_is_listed_for_schools_that_play_voices()
    {
        var source = _scratch.Course("sky");
        foreach (var line in new[] { Scratch.Ten, Scratch.Thirty, Scratch.Establish }) File.WriteAllBytes(OwnVoice(source, line), Mp3(line));

        var result = await Publish(source);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        Assert.Equal(new Voicing(3, 3, "fake-voice"), result.Voice);
        Assert.Equal(CourseFormat.VoiceSamples, result.Entry!.Format);
        Assert.Equal(3, result.OwnVoice);
    }

    /// <summary>The place a course states among its author's courses is listed with it, and only a school of the course format that reads it is offered the course.</summary>
    [Fact]
    public async Task A_course_that_states_its_place_in_a_list_is_listed_with_it_for_schools_that_read_it()
    {
        var source = _scratch.Course("sky");
        var manifest = Path.Combine(source, CoursePackage.ManifestFile);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"version\": 1,", "\"version\": 1, \"order\": 20,", StringComparison.Ordinal));

        var result = await Publish(source);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        Assert.Equal((20, CourseFormat.Order), (result.Entry!.Order, result.Entry.Format));
    }

    /// <summary>A course that says it is unfinished is listed as such, for the schools that can show it.</summary>
    [Fact]
    public async Task A_course_that_says_it_is_unfinished_is_listed_as_unfinished_for_schools_that_read_it()
    {
        var source = _scratch.Course("sky");
        var manifest = Path.Combine(source, CoursePackage.ManifestFile);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"version\": 1,", "\"version\": 1, \"unfinished\": true,", StringComparison.Ordinal));

        var result = await Publish(source);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        Assert.Equal((true, CourseFormat.Unfinished), (result.Entry!.Unfinished, result.Entry.Format));
    }

    [Fact]
    public async Task A_course_a_school_would_refuse_is_refused_with_the_schools_own_message()
    {
        var source = _scratch.Course("sky");
        File.WriteAllText(Path.Combine(source, "lessons", "mock-level-10.json"), "{ \"id\": \"mock-level-10\", \"oops\": 1 }");

        var result = await Publish(source);

        Assert.Equal(PublishOutcome.Refused, result.Outcome);
        Assert.Equal(CourseReader.Read(source).Refused!.Problem, result.Message);
        Assert.Contains("lessons/mock-level-10.json", result.Message, StringComparison.Ordinal);
        Assert.Empty(Catalog.Read().Courses);
        Assert.Empty(_speaker.Asked);
    }

    [Fact]
    public async Task A_second_version_is_published_beside_the_first_and_speaks_only_what_is_new()
    {
        await Publish(_scratch.Course("sky"));
        var second = _scratch.Course("sky", version: 2);
        var exercise = Path.Combine(second, "exercises", "mock-level-10.json");
        File.WriteAllText(exercise, File.ReadAllText(exercise).Replace(Scratch.Ten, "Hold it level for ten seconds.", StringComparison.Ordinal));

        var result = await Publish(second);

        Assert.Equal(PublishOutcome.Published, result.Outcome);
        Assert.Equal(new Voicing(3, 1, "fake-voice"), result.Voice);
        Assert.Equal([1, 2], Catalog.Read().Courses.Select(c => c.Version));
        Assert.True(File.Exists(Path.Combine(Catalog.Folder, "sky-1.zip")));
        Assert.Null(Installed(result.Entry!).Audio("us", LineAudio.FileName(Scratch.Ten)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(1)]
    public async Task The_same_version_or_a_lower_one_is_refused_and_the_catalog_stays_as_it_was(int version)
    {
        await Publish(_scratch.Course("sky", version: 2));
        var before = File.ReadAllBytes(Path.Combine(Catalog.Folder, "index.json"));

        var result = await Publish(_scratch.Course("sky", version));

        Assert.Equal(PublishOutcome.Refused, result.Outcome);
        Assert.Contains("already has version 2", result.Message, StringComparison.Ordinal);
        Assert.Equal(before, File.ReadAllBytes(Path.Combine(Catalog.Folder, "index.json")));
    }

    [Fact]
    public async Task Another_course_with_the_same_words_speaks_nothing()
    {
        await Publish(_scratch.Course("sky"));

        var result = await Publish(_scratch.Course("sea"));

        Assert.Equal(new Voicing(3, 0, "fake-voice"), result.Voice);
        Assert.Equal(3, _speaker.Asked.Count);
    }

    [Fact]
    public async Task A_course_with_more_lines_than_the_catalog_speaks_is_refused_unspoken()
    {
        var result = await Publisher(limits: PublishLimits.Default with { Lines = 2 }).PublishAsync(_scratch.Course("sky"), false, CancellationToken.None);

        Assert.Equal(PublishOutcome.Refused, result.Outcome);
        Assert.Contains("3 spoken lines", result.Message, StringComparison.Ordinal);
        Assert.Empty(_speaker.Asked);
    }

    [Fact]
    public async Task A_course_larger_than_the_catalog_takes_is_refused()
    {
        var limits = PublishLimits.Default with { Course = new ArchiveLimits(1000, 1000, 1000, 1000) };

        var result = await Publisher(limits: limits).PublishAsync(_scratch.Zipped(_scratch.Course("sky")), false, CancellationToken.None);

        Assert.Equal(PublishOutcome.Refused, result.Outcome);
        Assert.Contains("larger than", result.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_line_that_could_not_be_spoken_fails_the_publish_and_leaves_no_gap(bool breaks)
    {
        var speaker = breaks ? new FakeSpeaker { Breaks = true } : new FakeSpeaker { PassesOver = Scratch.Ten };

        var result = await Publisher(speaker).PublishAsync(_scratch.Course("sky"), false, CancellationToken.None);

        Assert.Equal(PublishOutcome.Failed, result.Outcome);
        Assert.False(File.Exists(Path.Combine(Catalog.Folder, "index.json")));
        Assert.False(File.Exists(Path.Combine(Catalog.Folder, "sky-1.zip")));
    }

    [Fact]
    public async Task What_is_not_a_course_at_all_is_refused()
    {
        File.WriteAllText(_scratch.In("notes.zip"), "not a zip");

        Assert.Equal(PublishOutcome.Refused, (await Publish(_scratch.In("notes.zip"))).Outcome);
        Assert.Equal(PublishOutcome.Refused, (await Publish(_scratch.In("nowhere"))).Outcome);
    }

    [Fact]
    public async Task Nothing_is_left_in_the_work_folder_published_or_not()
    {
        await Publish(_scratch.Course("sky"));
        await Publish(_scratch.Course("sky"));

        Assert.Empty(Directory.GetFileSystemEntries(_scratch.In("work")));
    }

    [Fact]
    public async Task A_catalog_somebody_else_is_changing_is_left_alone()
    {
        using var claim = Catalog.Claim();

        var result = await Publish(_scratch.Course("sky"));

        Assert.Equal(PublishOutcome.Failed, result.Outcome);
        Assert.Contains("another publish", result.Message, StringComparison.Ordinal);
    }
}
