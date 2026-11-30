using System.Security.Cryptography;

namespace PositiveRate.Publishing;

/// <summary>
/// The archive just made, looked at the way a school will: unpacked and read with the school's own code and the school's own limits,
/// and asked for the audio of every line. What passes here is what a school of this version installs.
/// </summary>
public static class PublishedArchive
{
    /// <summary>Why a school would not take the archive, or would lack a line's audio. Null when it is as it should be.</summary>
    /// <param name="into">A folder that is new or empty, to unpack into.</param>
    /// <param name="lines">The lines the course must have audio of.</param>
    public static string? Problem(string archive, string into, CourseManifest course, IReadOnlyCollection<string> lines)
    {
        var unpacked = CourseArchive.Unpack(archive, into);
        if (unpacked.Folder is not { } folder) return unpacked.Problem;

        var read = CourseReader.Read(folder);
        if (read.Course is not { } again) return read.Refused!.Problem;
        if (again.Manifest != course) return "The course in the archive is not the one that was read.";

        return lines.FirstOrDefault(line => Silent(again, LineAudio.FileName(line))) is { } silent ? $"The archive has no audio of the line: {silent}" : null;
    }

    /// <summary>A line has audio when the course's fallback audio has it: a voice of the course may say it too, but need not.</summary>
    private static bool Silent(CoursePackage course, string name) => course.FallbackAudio(name) is null;

    /// <summary>The SHA-256 of the archive, in lower-case hex: what the index lists and a school checks.</summary>
    public static string Sha256(string archive)
    {
        using var file = File.OpenRead(archive);
        return Convert.ToHexStringLower(SHA256.HashData(file));
    }
}
