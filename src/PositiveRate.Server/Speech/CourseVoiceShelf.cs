namespace PositiveRate.Server;

/// <summary>What a voice is to a course in this school.</summary>
public static class VoiceStates
{
    public const string Installed = "installed";

    /// <summary>The course has only a sample of the voice: it is downloaded from the catalog before it can be chosen.</summary>
    public const string Download = "download";

    /// <summary>The fallback audio, which is always here.</summary>
    public const string Synthetic = "synthetic";
}

/// <summary>One voice a course can be heard in, as the Courses page lists it.</summary>
/// <param name="State">One of <see cref="VoiceStates"/>.</param>
/// <param name="Default">The voice the course comes with.</param>
/// <param name="Sample">A line of it can be heard (<c>/voices/{id}/sample</c>).</param>
/// <param name="Size">Download size in bytes, where the course says. Only for a voice that is not here.</param>
/// <param name="Lines">How many lines the whole voice says, where the course says.</param>
/// <param name="Removable">It was downloaded, and its sample stays to get it back by.</param>
public sealed record CourseVoiceChoice(string Id, string Label, string State, bool Default, bool Sample, long? Size = null, int? Lines = null, bool Removable = false);

/// <summary>
/// The voices of one course for a student to choose among: those that are here, those the course only has a sample of
/// (downloaded one by one, <see cref="CatalogVoiceDownloader"/>), and last the synthetic voice.
/// Everything is read from the course's folder on request: nothing asks the catalog.
/// </summary>
public sealed class CourseVoiceShelf(CourseLibrary library, SpeechService speech, VoicePacks packs, CourseFolderGate gate, CourseInstaller installer)
{
    public IReadOnlyList<CourseVoiceChoice> For(string courseId)
    {
        var course = library.Require(courseId);
        var samples = VoiceSamples.In(course.Folder).ToDictionary(sample => sample.VoiceId);
        var synthetic = packs.Synthetic.Id;
        var own = course.Voices.Select(voice => voice.Id).ToHashSet(StringComparer.Ordinal);
        // A voice another course has counts as here too (its lines are shared), unless this course offers its own download of that voice.
        var here = speech.Choices(courseId).Where(voice => own.Contains(voice.Id) || !samples.ContainsKey(voice.Id)).ToList();

        var choices = here.Select(voice => voice.Id == synthetic
            ? new CourseVoiceChoice(voice.Id, voice.Label, VoiceStates.Synthetic, false, SyntheticSample(course) is not null)
            : new CourseVoiceChoice(voice.Id, voice.Label, VoiceStates.Installed, voice.Id == course.Manifest.DefaultVoice, SampleOf(course, voice.Id) is not null,
                Removable: own.Contains(voice.Id) && samples.ContainsKey(voice.Id) && voice.Id != course.Manifest.DefaultVoice)).ToList();

        // A voice the course only has a sample of comes before the synthetic one, which stays last.
        var toDownload = samples.Values.Where(sample => here.All(voice => voice.Id != sample.VoiceId))
            .Select(sample => new CourseVoiceChoice(sample.VoiceId, sample.Label, VoiceStates.Download, sample.VoiceId == course.Manifest.DefaultVoice, true, sample.Size, sample.Lines));
        var last = choices.FindIndex(choice => choice.State == VoiceStates.Synthetic);
        choices.InsertRange(last < 0 ? choices.Count : last, toDownload);
        return choices;
    }

    /// <summary>The audio a voice is sampled by in a course. Null when there is none to hear.</summary>
    public string? Sample(string courseId, string voiceId)
    {
        var course = library.Require(courseId);
        if (!CourseVoices.IsId(voiceId)) return null;

        return voiceId == packs.Synthetic.Id && course.Voices.All(voice => voice.Id != voiceId) ? SyntheticSample(course) : SampleOf(course, voiceId);
    }

    /// <summary>The voice's sample stays, so it can be downloaded again.</summary>
    /// <exception cref="NotFoundException">The course has no such voice.</exception>
    /// <exception cref="InvalidRequestException">The voice is the one the course comes with, or the course has no sample to have it back by.</exception>
    public async Task RemoveAsync(string courseId, string voiceId, CancellationToken ct)
    {
        if (!CourseVoices.IsId(voiceId) || library.Require(courseId).Voices.All(voice => voice.Id != voiceId)) throw new NotFoundException();
        if (For(courseId).FirstOrDefault(choice => choice.Id == voiceId) is not { Removable: true })
            throw new InvalidRequestException("Only a voice that was downloaded can be removed here. A voice you gave lines to yourself is changed on the course's voice page.");

        await installer.WritableAsync(courseId, ct);
        using var held = await gate.EnterAsync(ct);
        var folder = new DirectoryInfo(CourseVoices.Folder(library.Require(courseId).Folder, voiceId));
        if (!folder.Exists || folder.LinkTarget is not null) throw new NotFoundException();

        try
        {
            // Only what a voice's folder holds goes: the audio of lines and the voice's own manifest. Anything else stays, and the folder with it.
            foreach (var file in folder.EnumerateFiles().Where(file => file.Name == CourseVoices.Manifest || (LineAudio.IsAudioFile(file.Name) && LineAudio.IsName(Path.GetFileNameWithoutExtension(file.Name))))) file.Delete();
            if (!folder.EnumerateFileSystemInfos().Any()) folder.Delete();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConflictException($"The voice could not be removed: {e.Message}");
        }
    }

    /// <summary>A voice's sample: the one the course keeps for it, else the longest line the voice itself says in this course.</summary>
    private static string? SampleOf(CoursePackage course, string voiceId)
    {
        if (VoiceSamples.Of(course.Folder, voiceId) is { } sample) return sample.File;
        if (course.Voices.All(voice => voice.Id != voiceId)) return null;

        var folder = CourseVoices.Folder(course.Folder, voiceId);
        return VoiceSamples.LongestIn(Spoken(course), folder) is { } line ? LineAudio.Find(folder, LineAudio.FileName(line)) : null;
    }

    /// <summary>The synthetic voice saying what the other voices are sampled by, where it has that line; else the longest line it has.</summary>
    private string? SyntheticSample(CoursePackage course)
    {
        foreach (var sample in VoiceSamples.In(course.Folder))
            if (Fallback(course, Path.GetFileNameWithoutExtension(sample.File)) is { } same) return same;

        return Spoken(course).OrderByDescending(line => line.Length).ThenBy(line => line, StringComparer.Ordinal)
            .Select(line => Fallback(course, LineAudio.FileName(line))).FirstOrDefault(file => file is not null);
    }

    private string? Fallback(CoursePackage course, string name) => course.FallbackAudio(name) ?? packs.Fallback(name);

    private static IEnumerable<string> Spoken(CoursePackage course) => CourseLines.Of(course, EngineLines.All).Select(line => line.Text).Distinct(StringComparer.Ordinal);
}
