using System.IO.Compression;
using Xunit;

namespace PositiveRate.Publishing.Tests;

/// <summary>The steps of publishing, one at a time.</summary>
public sealed class StepsTests : IDisposable
{
    private readonly Scratch _scratch = new();

    public void Dispose() => _scratch.Dispose();

    private static CourseManifest Manifest(string id, int version) => new(id, 1, version, "Title", "Summary", "Author", "C172");

    private static CatalogEntry Entry(string id, int version, bool official = false, int format = 1) =>
        new(id, version, format, "Title", "Summary", "Author", "C172", 1, 2, official, $"{id}-{version}.zip", 10, new string('a', 64), DateTimeOffset.UnixEpoch);

    [Fact]
    public void A_folder_is_copied_and_the_authors_own_is_left_alone()
    {
        var source = _scratch.Course("sky");
        var before = Directory.GetFiles(source, "*", SearchOption.AllDirectories).Length;

        var taken = CourseIntake.Take(source, _scratch.In("work"), PublishLimits.Default.Course);

        Assert.Null(taken.Problem);
        Assert.Equal(_scratch.In("work", "sky"), taken.Folder);
        Assert.Equal(before, Directory.GetFiles(taken.Folder!, "*", SearchOption.AllDirectories).Length);
        File.Delete(Path.Combine(taken.Folder!, "manifest.json"));
        Assert.True(File.Exists(Path.Combine(source, "manifest.json")));
    }

    [Fact]
    public void An_archive_is_unpacked_as_a_school_unpacks_it()
    {
        var taken = CourseIntake.Take(_scratch.Zipped(_scratch.Course("sky")), _scratch.In("work"), PublishLimits.Default.Course);

        Assert.Null(taken.Problem);
        Assert.True(File.Exists(Path.Combine(taken.Folder!, "manifest.json")));
    }

    [Fact]
    public void An_archive_that_leaves_its_folder_is_refused_and_writes_nothing_outside()
    {
        var file = _scratch.In("evil.zip");
        using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
        {
            using var to = zip.CreateEntry("../evil.json").Open();
            to.Write("{}"u8);
        }

        var taken = CourseIntake.Take(file, _scratch.In("work", "into"), PublishLimits.Default.Course);

        Assert.Contains("leaves the course's folder", taken.Problem, StringComparison.Ordinal);
        Assert.False(File.Exists(_scratch.In("work", "evil.json")));
    }

    [Fact]
    public void What_is_not_there_is_refused()
    {
        Assert.Contains("no course folder or archive", CourseIntake.Take(_scratch.In("nothing"), _scratch.In("work"), PublishLimits.Default.Course).Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void A_folder_not_named_by_a_course_id_is_refused()
    {
        var source = _scratch.In("My Course");
        Directory.CreateDirectory(source);

        Assert.Contains("not named by a course id", CourseIntake.Take(source, _scratch.In("work"), PublishLimits.Default.Course).Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void A_folder_with_a_link_is_refused_before_anything_is_copied()
    {
        var source = _scratch.Course("sky");
        File.WriteAllText(_scratch.In("secret.txt"), "secret");
        File.CreateSymbolicLink(Path.Combine(source, "lessons", "secret.json"), _scratch.In("secret.txt"));

        var taken = CourseIntake.Take(source, _scratch.In("work"), PublishLimits.Default.Course);

        Assert.Contains("is a link", taken.Problem, StringComparison.Ordinal);
        Assert.False(Directory.Exists(_scratch.In("work", "sky")));
    }

    [Theory]
    [InlineData(3, 1_000_000, "more than 3 files")]
    [InlineData(1000, 100, "is larger than")]
    public void A_folder_is_held_to_the_limits(int entries, long bytes, string problem)
    {
        var taken = CourseIntake.Take(_scratch.Course("sky"), _scratch.In("work"), new ArchiveLimits(bytes, bytes, bytes, entries));

        Assert.Contains(problem, taken.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void The_catalog_takes_a_new_course_and_a_higher_version_only()
    {
        var index = new CatalogIndex(1, [Entry("sky", 1), Entry("sky", 3), Entry("ours", 2, official: true)]);

        Assert.Null(CatalogRules.Problem(index, Manifest("new", 1), false));
        Assert.Null(CatalogRules.Problem(index, Manifest("sky", 4), false));
        Assert.Contains("already has version 3", CatalogRules.Problem(index, Manifest("sky", 3), false), StringComparison.Ordinal);
        Assert.Contains("already has version 3", CatalogRules.Problem(index, Manifest("sky", 2), false), StringComparison.Ordinal);
    }

    [Fact]
    public void A_course_stays_ours_or_somebodys_as_it_was_first_published()
    {
        var index = new CatalogIndex(1, [Entry("sky", 1), Entry("ours", 2, official: true)]);

        Assert.Contains("can't be published as official", CatalogRules.Problem(index, Manifest("sky", 2), true), StringComparison.Ordinal);
        Assert.Contains("published as official too", CatalogRules.Problem(index, Manifest("ours", 3), false), StringComparison.Ordinal);
        Assert.Null(CatalogRules.Problem(index, Manifest("ours", 3), true));
    }

    [Fact]
    public void A_course_brings_its_prompts_with_the_entry_task_and_not_the_schools_own_lines()
    {
        var course = CourseReader.Read(_scratch.Course("sky")).Course!;

        Assert.True(course.Prompts.SetEquals([Scratch.Establish, Scratch.Ten, Scratch.Thirty]));
    }

    [Fact]
    public async Task A_line_is_spoken_once_and_then_taken_from_the_cache()
    {
        var speaker = new FakeSpeaker();
        var cache = new VoiceCache(_scratch.In("cache"), speaker);

        var first = await cache.FillAsync(["One.", "Two."], _scratch.In("a", "voice"), CancellationToken.None);
        var second = await cache.FillAsync(["Two.", "Three."], _scratch.In("b", "voice"), CancellationToken.None);

        Assert.Equal(new Voicing(2, 2, "fake-voice"), first);
        Assert.Equal(new Voicing(2, 1, "fake-voice"), second);
        Assert.Equal(["One.", "Two.", "Three."], speaker.Asked);
        Assert.Equal(speaker.Audio("Two."), File.ReadAllText(_scratch.In("b", "voice", LineAudio.FileName("Two.") + ".mp3")));
        Assert.Equal(2, Directory.GetFiles(_scratch.In("b", "voice")).Length);
        // Nothing but the lines is left in the cache: what was being spoken is cleared away.
        Assert.Equal(3, Directory.GetFileSystemEntries(_scratch.In("cache", "fake-voice")).Length);
    }

    [Fact]
    public async Task The_cache_is_kept_per_voice()
    {
        var other = new FakeSpeaker("other-voice");
        await new VoiceCache(_scratch.In("cache"), new FakeSpeaker()).FillAsync(["One."], _scratch.In("a"), CancellationToken.None);

        var voicing = await new VoiceCache(_scratch.In("cache"), other).FillAsync(["One."], _scratch.In("b"), CancellationToken.None);

        Assert.Equal(1, voicing.Spoken);
        Assert.Equal(other.Audio("One."), File.ReadAllText(_scratch.In("b", LineAudio.FileName("One.") + ".mp3")));
    }

    [Fact]
    public async Task A_line_the_speaker_passed_over_fails_and_nothing_of_that_lot_is_kept()
    {
        var cache = new VoiceCache(_scratch.In("cache"), new FakeSpeaker { PassesOver = "Two." });

        var failed = await Assert.ThrowsAsync<SpeechException>(() => cache.FillAsync(["One.", "Two."], _scratch.In("a"), CancellationToken.None));

        Assert.Contains("Two.", failed.Message, StringComparison.Ordinal);
        Assert.Empty(Directory.GetFileSystemEntries(_scratch.In("cache", "fake-voice")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("../elsewhere")]
    [InlineData(".hidden")]
    public async Task A_voice_whose_name_is_no_folder_name_is_not_used(string voice)
    {
        var cache = new VoiceCache(_scratch.In("cache"), new FakeSpeaker(voice));

        await Assert.ThrowsAsync<SpeechException>(() => cache.FillAsync(["One."], _scratch.In("a"), CancellationToken.None));
    }

    [Fact]
    public void The_archive_written_is_one_a_school_unpacks_with_audio_stored_as_it_is()
    {
        var folder = _scratch.Course("sky");
        Directory.CreateDirectory(Path.Combine(folder, "voice"));
        File.WriteAllText(Path.Combine(folder, "voice", "AB.mp3"), new string('a', 5000));
        var archive = _scratch.In("sky-1.zip");

        CourseArchiveWriter.Write(folder, archive, DateTimeOffset.UtcNow);

        using (var zip = ZipFile.OpenRead(archive))
        {
            Assert.All(zip.Entries, entry => Assert.StartsWith("sky/", entry.FullName, StringComparison.Ordinal));
            Assert.Equal(zip.Entries.Select(e => e.FullName).Order(StringComparer.Ordinal), zip.Entries.Select(e => e.FullName));
            var audio = zip.GetEntry("sky/voice/AB.mp3")!;
            Assert.Equal(audio.Length, audio.CompressedLength);
            Assert.True(zip.GetEntry("sky/manifest.json")!.CompressedLength < zip.GetEntry("sky/manifest.json")!.Length);
        }

        var unpacked = CourseArchive.Unpack(archive, _scratch.In("into"));
        Assert.Null(unpacked.Problem);
        Assert.Null(CourseReader.Read(unpacked.Folder!).Refused);
    }

    [Fact]
    public void An_archive_without_a_lines_audio_is_not_fit_to_publish()
    {
        var folder = _scratch.Course("sky");
        var course = CourseReader.Read(folder).Course!;
        var archive = _scratch.In("sky-1.zip");
        CourseArchiveWriter.Write(folder, archive, DateTimeOffset.UtcNow);

        var problem = PublishedArchive.Problem(archive, _scratch.In("check"), course.Manifest, [Scratch.Ten]);

        Assert.Contains("no audio of the line: " + Scratch.Ten, problem, StringComparison.Ordinal);
    }

    [Fact]
    public void A_catalog_folder_lists_what_was_added_and_keeps_every_archive()
    {
        var catalog = new CatalogFolder(_scratch.In("catalog"));
        Assert.Empty(catalog.Read().Courses);
        Directory.CreateDirectory(catalog.Folder);

        foreach (var version in new[] { 1, 2 })
        {
            var archive = _scratch.In($"made-{version}.zip");
            File.WriteAllText(archive, $"archive {version}");
            catalog.Add(archive, Entry("sky", version));
        }

        Assert.Equal([1, 2], catalog.Read().Courses.Select(c => c.Version));
        Assert.Equal("archive 1", File.ReadAllText(Path.Combine(catalog.Folder, "sky-1.zip")));
        Assert.Equal(["index.json", "sky-1.zip", "sky-2.zip"], Directory.GetFiles(catalog.Folder).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_version_taken_out_is_off_the_list_and_its_archive_is_gone()
    {
        var catalog = new CatalogFolder(_scratch.In("catalog"));
        Directory.CreateDirectory(catalog.Folder);
        foreach (var version in new[] { 1, 2 })
        {
            File.WriteAllText(_scratch.In("made.zip"), "archive");
            catalog.Add(_scratch.In("made.zip"), Entry("sky", version));
        }

        Assert.True(catalog.Remove("sky", 2));
        Assert.False(catalog.Remove("sky", 2));

        Assert.Equal(1, catalog.Read().Latest("sky")!.Version);
        Assert.False(File.Exists(Path.Combine(catalog.Folder, "sky-2.zip")));
        Assert.True(File.Exists(Path.Combine(catalog.Folder, "sky-1.zip")));
    }

    [Fact]
    public void A_catalog_is_claimed_by_one_publisher_at_a_time()
    {
        var catalog = new CatalogFolder(_scratch.In("catalog"));

        using (catalog.Claim())
        {
            Assert.Contains("another publish", Assert.Throws<IOException>(() => catalog.Claim()).Message, StringComparison.Ordinal);
        }

        catalog.Claim().Dispose();
    }

    [Fact]
    public void A_damaged_index_is_not_read_as_an_empty_catalog()
    {
        var catalog = new CatalogFolder(_scratch.In("catalog"));
        Directory.CreateDirectory(catalog.Folder);
        File.WriteAllText(Path.Combine(catalog.Folder, "index.json"), "{ \"format\": 1, \"courses\": [");

        Assert.Throws<InvalidDataException>(() => catalog.Read());
    }
}
