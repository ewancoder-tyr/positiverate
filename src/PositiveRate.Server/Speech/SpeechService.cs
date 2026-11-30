using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>Where the sound of a line comes from (<see cref="SoundKinds"/>). From names the voice, or the other course, when it is one of those.</summary>
public sealed record LineSource(string Kind, string? From = null);

/// <summary>The kinds of place a line's sound can come from, in the order they are asked.</summary>
public static class SoundKinds
{
    /// <summary>The chosen voice, as the course being flown carries it (a folder of its <c>voice/</c>).</summary>
    public const string Course = "course";

    /// <summary>The chosen voice, as another installed course carries it: the same words in the same voice.</summary>
    public const string Shared = "shared";

    /// <summary>Fallback audio: the course's (its <c>voice-fallback/</c> folder), or the school's fallback pack.</summary>
    public const string Fallback = "fallback";

    /// <summary>Fallback audio another installed course carries for the same words.</summary>
    public const string Other = "other";

    /// <summary>Nothing stored: Piper on this computer speaks it when asked.</summary>
    public const string Piper = "piper";

    /// <summary>Nothing at all. The browser's own speech says the line.</summary>
    public const string None = "none";
}

public sealed record LineSound(string File, LineSource Source);

/// <summary>
/// The audio of an instructor's line, for the course being flown. A course carries its recorded voices, the student chooses one,
/// and a line is said in that voice or by the fallback audio: no other voice stands in for a line the chosen one lacks. In order:
/// the chosen voice as the course carries it; the voice of the same name in another installed course that says the same words;
/// the fallback audio, which is Piper's: the course's, the school's fallback pack, another installed course's; and last, where this
/// computer has Piper, the line spoken now and kept in the data folder. With none of these there is no file, and the page says the line
/// with the browser's speech.
/// Everything before Piper is a few looks at the disk, so a prompt in flight is never kept waiting.
/// </summary>
public sealed class SpeechService(IConfiguration config, IWebHostEnvironment env, VoicePacks packs, CourseLibrary library, PiperSetup piper) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly string _cache = Path.Combine(Path.GetFullPath(config["Storage:DataDir"]!, env.ContentRootPath), "speech");

    public void Dispose() => _gate.Dispose();

    /// <summary>
    /// The voices of every installed course, the default one first. A voice is labelled as the course being flown labels it,
    /// else as another course does, else by its folder's name.
    /// </summary>
    /// <param name="courseId">The course being flown. Null, or a course that is not installed, is no course.</param>
    public IReadOnlyList<VoiceInfo> Voices(string? courseId) =>
        packs.InOrder(library.Voices(courseId).Select(voice => new VoiceInfo(voice.Id, voice.Label)));

    /// <summary>
    /// The voices a student can choose to hear a course in: <see cref="Voices"/>, and last the synthetic voice, which is the fallback
    /// audio taken for every line.
    /// </summary>
    public IReadOnlyList<VoiceInfo> Choices(string? courseId)
    {
        // The voice the course comes with is the first, so a device that never chose hears it.
        var own = courseId is null ? null : library.Find(courseId)?.Manifest.DefaultVoice;
        var recorded = Voices(courseId).OrderBy(voice => voice.Id != own).ToList();
        var synthetic = packs.Synthetic;
        return recorded.Any(voice => voice.Id == synthetic.Id) ? recorded : [.. recorded, synthetic];
    }

    /// <summary>
    /// The asked voice where it can be chosen, else the first there is, so a device that never chose hears a recorded voice where
    /// a course has one. The synthetic voice is no course's, so a line asked in it is the fallback audio's.
    /// </summary>
    public string? VoiceFor(string? courseId, string? asked)
    {
        var voices = Choices(courseId);
        return voices.Any(voice => voice.Id == asked) ? asked : voices[0].Id;
    }

    /// <summary>The stored audio of a line, without making any. Null when nothing has it.</summary>
    /// <param name="voiceId">As <see cref="VoiceFor"/> gives it. Null is no voice: the fallback audio alone.</param>
    /// <param name="courseId">Null, or a course that is not installed, is no course: only what the school and any course carry.</param>
    public LineSound? Stored(string spoken, string? voiceId, string? courseId)
    {
        var name = LineAudio.FileName(spoken);
        var course = courseId is null ? null : library.Find(courseId);
        if (course?.Audio(voiceId, name) is { } own) return new LineSound(own, new LineSource(SoundKinds.Course, voiceId));
        if (library.OtherVoice(course?.Id, voiceId, name) is { } shared) return new LineSound(shared.File, new LineSource(SoundKinds.Shared, shared.CourseId));
        if (course?.FallbackAudio(name) is { } fallback) return new LineSound(fallback, new LineSource(SoundKinds.Fallback));
        if (packs.Fallback(name) is { } pack) return new LineSound(pack, new LineSource(SoundKinds.Fallback));
        if (library.OtherAudio(course?.Id, name) is { } other) return new LineSound(other.File, new LineSource(SoundKinds.Other, other.CourseId));
        return null;
    }

    /// <summary>Where a line's sound comes from now, whether or not there is any.</summary>
    public LineSource SourceOf(string spoken, string? voiceId, string? courseId) =>
        Stored(spoken, voiceId, courseId)?.Source ?? new LineSource(piper.Live is null ? SoundKinds.None : SoundKinds.Piper);

    /// <summary>What is stored, else spoken by Piper now where this computer has it. Null when there is none.</summary>
    public async Task<LineSound?> SoundAsync(string spoken, string? voiceId, string? courseId, CancellationToken ct)
    {
        if (Stored(spoken, voiceId, courseId) is { } stored) return stored;
        if (piper.Live is not { } speaker) return null;

        Directory.CreateDirectory(_cache);
        var file = Path.Combine(_cache, LineAudio.FileName(spoken) + ".wav");
        var source = new LineSource(SoundKinds.Piper);
        if (File.Exists(file)) return new LineSound(file, source);

        await _gate.WaitAsync(ct);
        try
        {
            if (File.Exists(file)) return new LineSound(file, source);

            var partial = file + ".tmp";
            await speaker.WavAsync(spoken, partial, ct);
            File.Move(partial, file, true);
            return new LineSound(file, source);
        }
        catch (SpeechException)
        {
            return null;
        }
        finally
        {
            _gate.Release();
        }
    }
}
