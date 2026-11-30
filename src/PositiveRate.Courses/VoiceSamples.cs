using System.Text.Json;

namespace PositiveRate.Courses;

/// <summary>One voice of a course as its sample presents it.</summary>
/// <param name="VoiceId">The name of the voice's folder.</param>
/// <param name="File">The audio of the sample line.</param>
/// <param name="Size">The download size of the whole voice, in bytes. Null when the sample does not say.</param>
/// <param name="Lines">How many lines the whole voice says. Null when the sample does not say.</param>
public sealed record VoiceSample(string VoiceId, string Label, string File, long? Size = null, int? Lines = null);

/// <summary>
/// One line of each of a course's voices, kept apart from the voices themselves (course format 10): the folder <c>voice-samples/</c> holds
/// one folder per voice, with the audio of one line and a <c>pack.json</c> that names the voice for people. A published course comes with its
/// default voice alone, and these let a student hear every other voice before downloading it. A sample is never played as the voice: only
/// a folder under <c>voice/</c> is a voice the student can choose.
/// </summary>
public static class VoiceSamples
{
    public const string Folder = "voice-samples";

    /// <summary>Sorted by voice id.</summary>
    public static IReadOnlyList<VoiceSample> In(string courseFolder)
    {
        var samples = new DirectoryInfo(Path.Combine(courseFolder, Folder));
        if (!samples.Exists) return [];

        return [.. samples.EnumerateDirectories()
            .Where(folder => CourseVoices.IsId(folder.Name) && folder.LinkTarget is null)
            .OrderBy(folder => folder.Name, StringComparer.Ordinal)
            .Select(Of).OfType<VoiceSample>()];
    }

    /// <summary>Null when the course has no sample of the voice.</summary>
    public static VoiceSample? Of(string courseFolder, string voiceId) =>
        CourseVoices.IsId(voiceId) && new DirectoryInfo(Path.Combine(courseFolder, Folder, voiceId)) is { Exists: true, LinkTarget: null } folder ? Of(folder) : null;

    /// <summary>
    /// The line a course's voices are sampled by: the longest line that every one of the voices says. Null when the voices
    /// share no line (each is then sampled by its own longest line, <see cref="LongestIn"/>), or there is no voice.
    /// </summary>
    /// <param name="spoken">The lines the course says, as they are spoken.</param>
    public static string? Line(IEnumerable<string> spoken, IReadOnlyCollection<string> voiceFolders) =>
        voiceFolders.Count == 0 ? null : Longest(spoken.Where(line => voiceFolders.All(folder => LineAudio.Find(folder, LineAudio.FileName(line)) is not null)));

    /// <summary>A voice's sample where the voices share no line. Null when the voice says no line of the course.</summary>
    public static string? LongestIn(IEnumerable<string> spoken, string voiceFolder) =>
        Longest(spoken.Where(line => LineAudio.Find(voiceFolder, LineAudio.FileName(line)) is not null));

    /// <summary>Replaces the sample the voice had.</summary>
    /// <param name="audio">The audio of the sample line, from the voice's own folder.</param>
    /// <param name="size">Of the whole voice, in bytes.</param>
    /// <param name="lines">Of the whole voice.</param>
    public static void Write(string courseFolder, string voiceId, string label, string audio, long size, int lines)
    {
        var folder = Path.Combine(courseFolder, Folder, voiceId);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        File.Copy(audio, Path.Combine(folder, Path.GetFileName(audio)));
        File.WriteAllText(Path.Combine(folder, CourseVoices.Manifest), JsonSerializer.Serialize(new { label, size, lines }, Indented) + "\n");
    }

    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>Of two as long, the first in ordinal order, so the answer is the same everywhere.</summary>
    private static string? Longest(IEnumerable<string> lines) =>
        lines.OrderByDescending(line => line.Length).ThenBy(line => line, StringComparer.Ordinal).FirstOrDefault();

    private static VoiceSample? Of(DirectoryInfo folder)
    {
        var audio = folder.EnumerateFiles()
            .Where(file => file.LinkTarget is null && LineAudio.IsAudioFile(file.Name) && LineAudio.IsName(Path.GetFileNameWithoutExtension(file.Name))
                && file.Length <= LineAudio.MaxBytes && CourseVoiceFolder.LooksRight(file.FullName))
            .OrderBy(file => file.Name, StringComparer.Ordinal).FirstOrDefault();
        if (audio is null) return null;

        var (size, lines) = Whole(Path.Combine(folder.FullName, CourseVoices.Manifest));
        return new VoiceSample(folder.Name, CourseVoices.Label(folder.FullName) ?? folder.Name, audio.FullName, size, lines);
    }

    /// <summary>What a sample's manifest says of the whole voice. It may come from anywhere, so what can't be read is simply not known.</summary>
    private static (long? Size, int? Lines) Whole(string manifest)
    {
        try
        {
            if (!File.Exists(manifest) || new FileInfo(manifest).Length > 64 * 1024) return (null, null);

            using var json = JsonDocument.Parse(File.ReadAllBytes(manifest));
            if (json.RootElement.ValueKind != JsonValueKind.Object) return (null, null);

            long? size = json.RootElement.TryGetProperty("size", out var s) && s.TryGetInt64(out var bytes) && bytes >= 0 ? bytes : null;
            int? lines = json.RootElement.TryGetProperty("lines", out var l) && l.TryGetInt32(out var count) && count >= 0 ? count : null;
            return (size, lines);
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return (null, null);
        }
    }
}
