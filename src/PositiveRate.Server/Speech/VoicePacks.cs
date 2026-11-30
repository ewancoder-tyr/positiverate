using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>A voice the student can choose.</summary>
public sealed record VoiceInfo(string Id, string Label);

/// <summary>
/// The school's own audio: the fallback pack, one folder under the pack folder with a pack.json and one audio file per line, named as
/// <see cref="LineAudio.FileName"/> names it. It is made with Piper (dev/voice/piper-pack.mjs) and is asked after the chosen voice.
/// Recorded voices are never the school's: every course carries its own (<see cref="CourseVoices"/>).
/// The school only says which voice comes first where there are several.
/// </summary>
public sealed class VoicePacks(IConfiguration config, IWebHostEnvironment env)
{
    private readonly string? _root = config["Speech:PackDir"] is { Length: > 0 } dir ? Path.GetFullPath(dir, env.ContentRootPath) : null;
    private readonly string? _default = config["Speech:DefaultVoice"];
    private readonly string? _fallback = config["Speech:FallbackVoice"] is { Length: > 0 } id ? id : null;

    /// <summary>The synthetic voice's label where voices are chosen.</summary>
    public const string SyntheticLabel = "Piper (synthetic)";

    /// <summary>
    /// The synthetic voice as one a student can choose. No course has a voice of that name, so every
    /// line then falls to the fallback audio, which is how the choice works.
    /// </summary>
    public VoiceInfo Synthetic => new(_fallback is not null && CourseVoices.IsId(_fallback) ? _fallback : "piper", SyntheticLabel);

    /// <summary>The default voice first, then by id.</summary>
    public IReadOnlyList<VoiceInfo> InOrder(IEnumerable<VoiceInfo> voices) =>
        [.. voices.OrderBy(voice => voice.Id != _default).ThenBy(voice => voice.Id, StringComparer.Ordinal)];

    /// <summary>Null when the school has no fallback pack, or the pack lacks the line.</summary>
    public string? Fallback(string fileName)
    {
        if (_root is null || _fallback is null || !CourseVoices.IsId(_fallback) || !LineAudio.IsName(fileName)) return null;

        var folder = Path.Combine(_root, _fallback);
        return File.Exists(Path.Combine(folder, CourseVoices.Manifest)) ? LineAudio.Find(folder, fileName) : null;
    }
}
