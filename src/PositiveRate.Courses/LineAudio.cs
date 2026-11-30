using System.Security.Cryptography;
using System.Text;

namespace PositiveRate.Courses;

/// <summary>
/// How the audio of a spoken line is named, wherever it is kept. Whoever makes audio for a course names it by this rule, so the school finds it.
/// </summary>
public static class LineAudio
{
    /// <summary>
    /// Holds a course's voices, one folder each (<see cref="CourseVoices"/>). The student chooses one, and what it lacks is said by the fallback audio.
    /// </summary>
    public const string Folder = "voice";

    /// <summary>
    /// Holds what the catalog's publisher speaks with Piper for every line of the course.
    /// Asked only after the chosen voice, so it never replaces a recorded voice saying the same words.
    /// </summary>
    public const string FallbackFolder = "voice-fallback";

    public const string Extension = ".mp3";

    /// <summary>
    /// Opus in an Ogg file: far smaller for speech than mp3, so a release carries its audio this way (<c>packaging/opus-audio.py</c>).
    /// No browser needs to know Opus: the school's pages decode it themselves.
    /// </summary>
    public const string OpusExtension = ".opus";

    /// <summary>For one line, in bytes. A long line recorded at a high bit rate is a few hundred KB.</summary>
    public const int MaxBytes = 2 * 1024 * 1024;

    /// <summary>The naming rule in words, for whoever makes audio outside the school.</summary>
    public const string Rule =
        "One mp3 file per line. The file's name is the first 32 hexadecimal digits, in upper case, of the SHA-256 of the line's spoken text " +
        "encoded as UTF-8, followed by .mp3. The text must match to the letter: no added line break, and a different comma is a different line. " +
        "Example: the line \"Not passed. Once more.\" is the file 8FD63E6B4336409D1396A063BE2EF8A6.mp3. " +
        "A line may be Opus in an Ogg file instead, named the same way and ending in .opus; where a folder holds both, the mp3 is played.";

    private const int NameLength = 32;

    /// <summary>Without the extension.</summary>
    public static string FileName(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..NameLength];

    /// <summary>Takes the name without its extension.</summary>
    public static bool IsName(string name) => name.Length == NameLength && name.All(c => char.IsAsciiDigit(c) || c is >= 'A' and <= 'F');

    public static bool IsAudioFile(string fileName) => Path.GetExtension(fileName) is Extension or OpusExtension;

    /// <summary>
    /// Null when the folder has no audio of the line. The mp3 wins over the Opus file, because it is what a person or Piper put there last.
    /// The name must be one <see cref="IsName"/> accepts.
    /// </summary>
    public static string? Find(string folder, string name)
    {
        var mp3 = Path.Combine(folder, name + Extension);
        if (File.Exists(mp3)) return mp3;

        var opus = Path.Combine(folder, name + OpusExtension);
        return File.Exists(opus) ? opus : null;
    }

    /// <summary>Anything that is neither mp3 nor Opus is taken for a wav, which is what Piper speaks on the spot.</summary>
    public static string ContentType(string file) =>
        file.EndsWith(Extension, StringComparison.Ordinal) ? "audio/mpeg" : file.EndsWith(OpusExtension, StringComparison.Ordinal) ? "audio/ogg; codecs=opus" : "audio/wav";

    public static bool LooksRight(string fileName, ReadOnlySpan<byte> head) =>
        Path.GetExtension(fileName) == OpusExtension ? LooksLikeOpus(head) : LooksLikeMp3(head);

    /// <summary>How many of a file's first bytes <see cref="LooksRight"/> needs.</summary>
    public const int HeadLength = 36;

    /// <summary>An Ogg page whose first packet is the Opus header. It does not prove the rest of the file plays.</summary>
    public static bool LooksLikeOpus(ReadOnlySpan<byte> head) =>
        head.Length >= HeadLength && head[..4].SequenceEqual("OggS"u8) && head[26] == 1 && head.Slice(28, 8).SequenceEqual("OpusHead"u8);

    /// <summary>
    /// An ID3 tag, or the sync bits of an MPEG audio frame of layer III. It tells an mp3 from a wav, a text, or a picture under the
    /// wrong name; it does not prove the rest of the file plays.
    /// </summary>
    public static bool LooksLikeMp3(ReadOnlySpan<byte> head)
    {
        if (head.Length < 4) return false;
        if (head[0] == 'I' && head[1] == 'D' && head[2] == '3') return true;

        // Frame sync (11 bits), any MPEG version but the reserved one, layer III, a real bit rate and sample rate.
        return head[0] == 0xFF && (head[1] & 0xE0) == 0xE0 && (head[1] & 0x18) != 0x08 && (head[1] & 0x06) == 0x02
            && (head[2] & 0xF0) != 0xF0 && (head[2] & 0xF0) != 0x00 && (head[2] & 0x0C) != 0x0C;
    }
}
