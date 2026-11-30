using System.Text.Json;

namespace PositiveRate.Courses;

/// <param name="Id">The name of the voice's folder under the course's voice folder.</param>
public sealed record CourseVoiceInfo(string Id, string Label);

/// <summary>
/// The voices a course carries: each a folder under its voice folder, named by the voice's id (<c>voice/us/</c>, <c>voice/uk/</c>, any plain
/// name), holding one audio file per line the voice says. A voice need not say every line: what it lacks is said by the fallback audio.
/// The folders are read whenever they are asked about, so a voice added while the school runs is there at once.
/// </summary>
public static class CourseVoices
{
    /// <summary>
    /// The file in a voice's folder that may give it a name for people (<c>{ "label": "American" }</c>). Whoever records a voice may keep
    /// more in it. Without it the voice is called by its folder's name.
    /// </summary>
    public const string Manifest = "pack.json";

    private const int MaxIdLength = 32;
    private const int MaxLabelLength = 40;
    private const int MaxManifestBytes = 4 * 1024 * 1024;

    /// <summary>An id becomes a folder's name and comes from requests, so it is lower-case letters, digits, and dashes only.</summary>
    public static bool IsId(string id) =>
        id.Length is > 0 and <= MaxIdLength && id.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '-');

    /// <summary>Sorted by id.</summary>
    public static IReadOnlyList<CourseVoiceInfo> In(string courseFolder)
    {
        var voice = new DirectoryInfo(Path.Combine(courseFolder, LineAudio.Folder));
        if (!voice.Exists) return [];

        return [.. voice.EnumerateDirectories()
            .Where(folder => IsId(folder.Name) && folder.LinkTarget is null)
            .OrderBy(folder => folder.Name, StringComparer.Ordinal)
            .Select(folder => new CourseVoiceInfo(folder.Name, Label(folder.FullName) ?? folder.Name))];
    }

    /// <summary>The id must be one <see cref="IsId"/> accepts.</summary>
    public static string Folder(string courseFolder, string voiceId) => Path.Combine(courseFolder, LineAudio.Folder, voiceId);

    /// <summary>Null when the voice's folder does not say what it is called, or says it in a way that can't be read.</summary>
    public static string? Label(string voiceFolder)
    {
        var file = new FileInfo(Path.Combine(voiceFolder, Manifest));
        if (!file.Exists || file.Length > MaxManifestBytes) return null;

        try
        {
            using var manifest = JsonDocument.Parse(File.ReadAllBytes(file.FullName));
            return manifest.RootElement.ValueKind == JsonValueKind.Object && manifest.RootElement.TryGetProperty("label", out var label)
                && label.ValueKind == JsonValueKind.String && label.GetString()!.Trim() is { Length: > 0 and <= MaxLabelLength } text ? text : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
