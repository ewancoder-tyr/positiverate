namespace PositiveRate.Server;

/// <summary>One line of a course with where its sound comes from now. See <see cref="CourseLine"/> for the rest. File is the audio file's name without its extension.</summary>
public sealed record VoiceLine(string Text, string File, bool Engine, LineSource Source);

/// <summary>The voices of one course, for the page and for a script or an AI assistant that makes audio.</summary>
/// <param name="Folder">The course's voice folder on this computer. Each voice is a folder in it, named by the voice; a file put into one by hand is heard at once.</param>
/// <param name="Voice">The voice the lines' sources are given for: the asked one where the course carries it (or wherever it was asked for exactly), else its first. Null when it carries none.</param>
/// <param name="Writable">False for a course in a read-only folder: nothing can be put into Folder by hand. Adding a line's audio through the school copies the course into the folder the school writes, and Folder then names the copy's.</param>
/// <param name="Rule">How a line's audio file is named, in words.</param>
public sealed record CourseVoiceResponse(
    string CourseId, string Title, int Version, string Folder, IReadOnlyList<VoiceInfo> Voices, string? Voice, bool Writable, string Rule, int MaxBytes, IReadOnlyList<VoiceLine> Lines, PiperStatus Piper);

/// <summary>
/// The voices of a course. A voice is a folder of the course's <c>voice/</c> folder and lies nowhere else, so it travels with the folder,
/// an export, and a plain zip. A voice is begun by adding its first line.
/// A line's file is looked for on every request, so nothing is cached, and removing a file brings back the sound the line had before.
/// A line's audio may change while an exercise is recorded: audio is not graded, and a recording holds none of it.
/// A course in a read-only folder is first copied into the folder the school writes (<see cref="CourseInstaller.WritableAsync"/>), which is
/// not done while an exercise is recorded.
/// </summary>
public sealed class CourseVoice(CourseLibrary library, SpeechService speech, PiperSetup piper, CourseFolderGate gate, CourseInstaller installer)
{
    /// <summary>The most voices a course may be given through the school.</summary>
    public const int MaxVoices = 16;

    /// <param name="exact">True answers for the asked voice even when the course doesn't have it yet: a voice about to be begun, whose every line is still the fallback's.</param>
    public CourseVoiceResponse Lines(string courseId, string? voiceId, bool lookForPiper = false, bool exact = false)
    {
        var course = library.Require(courseId);
        var status = lookForPiper ? piper.Find() : piper.Status;
        var voices = speech.Voices(course.Id);
        var voice = exact && voiceId is not null && CourseVoices.IsId(voiceId) ? voiceId : speech.VoiceFor(course.Id, voiceId);
        var lines = CourseLines.Of(course, EngineLines.All)
            .Select(line => new VoiceLine(line.Text, line.File, line.Engine, speech.SourceOf(line.Text, voice, course.Id)))
            .ToList();
        var writable = library.PlaceOf(course.Id) is { } place && library.IsWritable(place);
        return new CourseVoiceResponse(course.Id, course.Manifest.Title, course.Manifest.Version, Path.Combine(course.Folder, LineAudio.Folder), voices, voice, writable, LineAudio.Rule, LineAudio.MaxBytes, lines, status);
    }

    /// <summary>Stores an mp3 or Opus file as a line in one of the course's voices, replacing any that voice had. A voice the course doesn't have yet is begun.</summary>
    /// <param name="spoken">The line as it is spoken: the text the file is named by.</param>
    /// <param name="audio">Read to the end or to the size limit.</param>
    /// <exception cref="InvalidRequestException">The voice's name is not plain, the course does not say the line, or the file is neither an mp3 nor an Opus file, or too large.</exception>
    public async Task AddAsync(string courseId, string voiceId, string spoken, Stream audio, CancellationToken ct)
    {
        RequireVoiceId(voiceId);
        var name = Name(library.Require(courseId), spoken);
        var bytes = await ReadAsync(audio, ct);
        if (bytes.Length == 0) throw new InvalidRequestException("The file is empty.");
        var opus = LineAudio.LooksLikeOpus(bytes);
        if (!opus && !LineAudio.LooksLikeMp3(bytes)) throw new InvalidRequestException("The file is not an mp3. A line's audio must be an mp3 file, or Opus in an Ogg file.");

        await installer.WritableAsync(courseId, ct);
        using var held = await gate.EnterAsync(ct);
        // Asked again inside the gate: the course may have been replaced or removed while the file was read.
        var course = library.Require(courseId);
        var folder = CourseVoices.Folder(course.Folder, voiceId);
        if (!Directory.Exists(folder) && course.Voices.Count >= MaxVoices) throw new InvalidRequestException($"The course has {MaxVoices} voices already, the most it may have.");

        InFiles(() =>
        {
            Directory.CreateDirectory(folder);
            Put(folder, name, partial => File.WriteAllBytes(partial, bytes), opus ? LineAudio.OpusExtension : LineAudio.Extension);
        });
    }

    /// <summary>The line then sounds as the fallback says it. A voice left without a line is gone.</summary>
    /// <exception cref="NotFoundException">The course has no such voice, or the voice does not say the line.</exception>
    public async Task RemoveAsync(string courseId, string voiceId, string spoken, CancellationToken ct)
    {
        RequireVoiceId(voiceId);
        var name = Name(library.Require(courseId), spoken);
        if (library.Require(courseId).Audio(voiceId, name) is null) throw new NotFoundException();

        await installer.WritableAsync(courseId, ct);
        using var held = await gate.EnterAsync(ct);
        var folder = CourseVoices.Folder(library.Require(courseId).Folder, voiceId);
        if (LineAudio.Find(folder, name) is null) throw new NotFoundException();

        InFiles(() =>
        {
            // Both kinds go, or the line would still sound as the other.
            File.Delete(Path.Combine(folder, name + LineAudio.Extension));
            File.Delete(Path.Combine(folder, name + LineAudio.OpusExtension));
            // Only an empty folder goes: one that still holds the voice's manifest, or anything else, stays.
            if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
        });
    }

    private static void RequireVoiceId(string voiceId)
    {
        if (!CourseVoices.IsId(voiceId)) throw new InvalidRequestException("A voice's name is lower-case letters, digits, and dashes, at most 32 of them: it is the name of its folder.");
    }

    /// <summary>
    /// Writes a line's audio under a name every reader of a course passes over (<see cref="CourseJunk"/>), then moves it into place,
    /// so a line is never served half written. The line's file of the other kind is deleted: a folder holds one file per line.
    /// </summary>
    public static void Put(string voiceFolder, string name, Action<string> write, string extension = LineAudio.Extension)
    {
        var partial = Path.Combine(voiceFolder, "._" + name + ".tmp");
        try
        {
            write(partial);
            File.Move(partial, Path.Combine(voiceFolder, name + extension), true);
            File.Delete(Path.Combine(voiceFolder, name + (extension == LineAudio.Extension ? LineAudio.OpusExtension : LineAudio.Extension)));
        }
        finally
        {
            if (File.Exists(partial)) File.Delete(partial);
        }
    }

    /// <summary>Only the lines a course says are ever written, so nothing else can be put into a course through the school.</summary>
    private static string Name(CoursePackage course, string spoken) =>
        CourseLines.Of(course, EngineLines.All).Any(line => line.Text == spoken)
            ? LineAudio.FileName(spoken)
            : throw new InvalidRequestException("The course does not say that line, so it can't have audio. The text must match the spoken line to the letter.");

    private static async Task<byte[]> ReadAsync(Stream audio, CancellationToken ct)
    {
        using var kept = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await audio.ReadAsync(buffer, ct)) > 0)
        {
            if (kept.Length + read > LineAudio.MaxBytes) throw new InvalidRequestException($"The file is larger than {LineAudio.MaxBytes / (1024 * 1024)} MB, the most the audio of one line may be.");
            kept.Write(buffer, 0, read);
        }

        return kept.ToArray();
    }

    private static void InFiles(Action change)
    {
        try
        {
            change();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConflictException($"The course's voice folder couldn't be changed: {e.Message}");
        }
    }
}
