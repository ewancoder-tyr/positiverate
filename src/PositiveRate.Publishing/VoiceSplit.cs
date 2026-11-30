namespace PositiveRate.Publishing;

/// <param name="Folder">The voice's folder: still in the course when it is the default voice, else moved aside.</param>
/// <param name="Sample">The audio of the line the voice is sampled by, in that folder. Null when the voice says no line of the course.</param>
/// <param name="Lines">How many lines of the course the voice says.</param>
/// <param name="Bytes">How large the audio of those lines is.</param>
/// <param name="Aside">Whether the voice was moved out of the course, to be downloaded apart from it.</param>
public sealed record SplitVoice(string Id, string Label, string Folder, string? Sample, int Lines, long Bytes, bool Aside);

/// <summary>
/// Splits a course's voices for publishing: the course keeps only its default voice, every other voice is moved aside to
/// become a separate download, and one line of each voice is kept in the course as a sample (<see cref="VoiceSamples"/>), so a student
/// can hear a voice before downloading it. The sample is the longest line every voice says, so all are heard saying the same words.
/// </summary>
public static class VoiceSplit
{
    /// <summary>Why the course's voices can't be split. Null when they can.</summary>
    public static string? Problem(CoursePackage course) =>
        course.Manifest.DefaultVoice is { } voice && course.Voices.All(v => v.Id != voice)
            ? $"The manifest names '{voice}' as the default voice, and the course has no voice of that name in its {LineAudio.Folder} folder."
            : null;

    /// <summary>Moves every voice but the default one into its own folder under <paramref name="aside"/>, and says what each voice is sampled by.</summary>
    /// <param name="spoken">The lines the course says, as they are spoken.</param>
    public static IReadOnlyList<SplitVoice> Split(CoursePackage course, IReadOnlyCollection<string> spoken, string aside)
    {
        var folders = course.Voices.ToDictionary(voice => voice.Id, voice => CourseVoices.Folder(course.Folder, voice.Id));
        var shared = VoiceSamples.Line(spoken, folders.Values);
        var names = spoken.Select(LineAudio.FileName).ToHashSet(StringComparer.Ordinal);
        var voices = new List<SplitVoice>();
        foreach (var voice in course.Voices)
        {
            var folder = folders[voice.Id];
            var isAside = voice.Id != course.Manifest.DefaultVoice;
            if (isAside)
            {
                Directory.CreateDirectory(aside);
                Directory.Move(folder, folder = Path.Combine(aside, voice.Id));
            }

            var lines = new DirectoryInfo(folder).EnumerateFiles()
                .Where(file => file.LinkTarget is null && LineAudio.IsAudioFile(file.Name) && names.Contains(Path.GetFileNameWithoutExtension(file.Name))).ToList();
            var line = shared ?? VoiceSamples.LongestIn(spoken, folder);
            voices.Add(new SplitVoice(voice.Id, voice.Label, folder, line is null ? null : LineAudio.Find(folder, LineAudio.FileName(line)), lines.Count, lines.Sum(file => file.Length), isAside));
        }

        // A voice folder left with no voice in it is no folder a course needs.
        var all = Path.Combine(course.Folder, LineAudio.Folder);
        if (Directory.Exists(all) && !Directory.EnumerateFileSystemEntries(all).Any()) Directory.Delete(all);
        return voices;
    }

    /// <summary>Writes the sample of every voice into the course. A voice that says no line of the course has none.</summary>
    /// <param name="sizes">How large each voice is to download, where that is known better than by its audio's size.</param>
    public static void WriteSamples(string courseFolder, IEnumerable<SplitVoice> voices, IReadOnlyDictionary<string, long>? sizes = null)
    {
        foreach (var voice in voices.Where(voice => voice.Sample is not null))
            VoiceSamples.Write(courseFolder, voice.Id, voice.Label, voice.Sample!, sizes is not null && sizes.TryGetValue(voice.Id, out var size) ? size : voice.Bytes, voice.Lines);
    }
}
