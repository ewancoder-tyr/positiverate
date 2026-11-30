using System.IO.Compression;

namespace PositiveRate.Courses;

/// <summary>
/// One voice of a course as its own file, downloaded apart from the course: a zip with the voice's <c>pack.json</c> and one audio file
/// per line, nothing in folders. The publisher writes it and a school unpacks it, with this same class. It is untrusted, so
/// a school takes from it only what a voice's folder may hold: files named as the audio of lines the course says, of the kind their names
/// say, within the size a line may have. Anything else in it is skipped.
/// </summary>
public static class VoiceArchive
{
    public const long MaxArchiveBytes = 256L * 1024 * 1024;

    public const int MaxEntries = 20_000;

    private const int MaxManifestBytes = 4 * 1024 * 1024;

    /// <summary>The name of a voice's archive, which is also its address relative to the index.</summary>
    public static string Name(string courseId, int version, string voiceId) => $"{courseId}-{version}-voice-{voiceId}.zip";

    /// <summary>Packs the voice's manifest and the audio of its lines. Anything else in the folder is left out.</summary>
    /// <param name="archive">Must not exist.</param>
    /// <param name="written">The time every entry carries.</param>
    /// <returns>How many lines' audio the archive holds.</returns>
    public static int Write(string voiceFolder, string archive, DateTimeOffset written)
    {
        var lines = 0;
        using var file = new FileStream(archive, FileMode.CreateNew, FileAccess.Write);
        using var zip = new ZipArchive(file, ZipArchiveMode.Create);
        foreach (var from in new DirectoryInfo(voiceFolder).EnumerateFiles().Where(f => f.LinkTarget is null).OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            var line = IsLine(from.Name);
            if (!line && from.Name != CourseVoices.Manifest) continue;

            // Audio is as small as it gets already.
            var entry = zip.CreateEntry(from.Name, line ? CompressionLevel.NoCompression : CompressionLevel.Optimal);
            entry.LastWriteTime = written;
            using var source = from.OpenRead();
            using var target = entry.Open();
            source.CopyTo(target);
            if (line) lines++;
        }

        return lines;
    }

    /// <summary>Takes only what a voice of the course may hold.</summary>
    /// <param name="into">A folder that is new or empty.</param>
    /// <param name="names">The names the course's lines' audio can have (<see cref="CourseLines.Names"/>).</param>
    /// <returns>How many lines' audio was taken.</returns>
    /// <exception cref="InvalidDataException">The archive is damaged, too large, or holds no line of the course.</exception>
    public static int Unpack(Stream archive, string into, IReadOnlySet<string> names)
    {
        if (archive.Length > MaxArchiveBytes) throw new InvalidDataException($"The voice is larger than {MaxArchiveBytes / (1024 * 1024)} MB, the most a voice may be.");

        try
        {
            using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);
            if (zip.Entries.Count > MaxEntries) throw new InvalidDataException("The voice's archive holds more files than a voice may have.");

            Directory.CreateDirectory(into);
            var lines = 0;
            foreach (var entry in zip.Entries)
            {
                // Only plain names: nothing in a folder, so nothing can be written outside the voice. A backslash or a colon
                // is no part of a name on any system, and on Windows either would name a folder or a drive.
                if (entry.FullName != entry.Name || entry.Name.Length == 0 || entry.Name.AsSpan().IndexOfAny('\\', ':') >= 0) continue;

                var line = IsLine(entry.Name) && names.Contains(Path.GetFileNameWithoutExtension(entry.Name));
                if (!line && entry.Name != CourseVoices.Manifest) continue;
                if (entry.Length > (line ? LineAudio.MaxBytes : MaxManifestBytes)) continue;

                var bytes = Read(entry, (int)entry.Length);
                if (line && !LineAudio.LooksRight(entry.Name, bytes)) continue;

                File.WriteAllBytes(Path.Combine(into, entry.Name), bytes);
                if (line) lines++;
            }

            return lines > 0 ? lines : throw new InvalidDataException("The voice's archive holds no audio of a line this course says.");
        }
        catch (InvalidDataException)
        {
            throw;
        }
        catch (Exception e) when (e is IOException or NotSupportedException)
        {
            throw new InvalidDataException($"The voice's archive can't be read: {e.Message}", e);
        }
    }

    /// <summary>An entry's bytes, and never more than it said it holds: a zip can lie about that.</summary>
    private static byte[] Read(ZipArchiveEntry entry, int length)
    {
        using var from = entry.Open();
        var bytes = new byte[length];
        var read = from.ReadAtLeast(bytes, length, throwOnEndOfStream: false);
        if (read != length || from.ReadByte() != -1) throw new InvalidDataException("The voice's archive is damaged: a file in it is not the size it says.");
        return bytes;
    }

    private static bool IsLine(string fileName) => LineAudio.IsAudioFile(fileName) && LineAudio.IsName(Path.GetFileNameWithoutExtension(fileName));
}
