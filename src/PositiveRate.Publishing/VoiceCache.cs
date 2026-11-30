namespace PositiveRate.Publishing;

/// <param name="Lines">How many lines the course has audio of.</param>
/// <param name="Spoken">How many of them were spoken now. The rest were spoken before, for this course or another.</param>
public sealed record Voicing(int Lines, int Spoken, string Voice);

/// <summary>
/// The audio of every line ever spoken for the catalog: one folder per voice, one mp3 per line, named as the school names a line's audio
/// (<see cref="LineAudio.FileName"/>). It is shared by all courses, so words said in two courses, or in two versions of one, are spoken once.
/// A line is in it whole or not at all: it is spoken somewhere else in the folder and moved into place.
/// </summary>
public sealed class VoiceCache(string folder, ILineSpeaker speaker)
{
    /// <summary>Speaks the lines the cache has no audio of, then copies every line's audio into <paramref name="voiceFolder"/>, the course's fallback folder.</summary>
    /// <param name="voiceFolder">The folder of the course that takes the audio, made here.</param>
    /// <exception cref="SpeechException">A line could not be spoken. The folder is then not complete.</exception>
    public async Task<Voicing> FillAsync(IReadOnlyCollection<string> lines, string voiceFolder, CancellationToken ct)
    {
        var voice = speaker.Voice;
        if (voice.Length == 0 || voice[0] == '.' || !voice.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.'))
            throw new SpeechException($"The voice's name '{voice}' can't be a folder's name.");

        var kept = Path.Combine(folder, voice);
        Directory.CreateDirectory(kept);
        var names = lines.Distinct(StringComparer.Ordinal).ToDictionary(line => LineAudio.FileName(line) + LineAudio.Extension, StringComparer.Ordinal);
        var missing = names.Where(line => !File.Exists(Path.Combine(kept, line.Key))).ToList();
        if (missing.Count > 0) await SpeakAsync(missing, kept, ct);

        Directory.CreateDirectory(voiceFolder);
        foreach (var name in names.Keys) File.Copy(Path.Combine(kept, name), Path.Combine(voiceFolder, name), true);
        return new Voicing(names.Count, missing.Count, voice);
    }

    private async Task SpeakAsync(List<KeyValuePair<string, string>> missing, string kept, CancellationToken ct)
    {
        // Two publishes may speak at once, each in its own folder.
        var speaking = Path.Combine(kept, ".speaking-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(speaking);
        try
        {
            await speaker.SpeakAsync([.. missing.Select(line => new LineToSpeak(line.Value, Path.Combine(speaking, line.Key)))], ct);
            // All of them are looked at before any is kept: a speaker that passed over a line fails the whole lot.
            foreach (var (name, text) in missing)
            {
                var spoken = new FileInfo(Path.Combine(speaking, name));
                if (!spoken.Exists || spoken.Length == 0) throw new SpeechException($"No audio was made for the line: {text}");
            }

            foreach (var (name, _) in missing) File.Move(Path.Combine(speaking, name), Path.Combine(kept, name), true);
        }
        finally
        {
            Directory.Delete(speaking, true);
        }
    }
}
