using System.IO.Compression;

namespace PositiveRate.Courses;

/// <summary>Exactly one of the two is set.</summary>
public sealed record UnpackedCourse(string? Folder, string? Problem);

/// <summary>The school's limits are <see cref="Default"/>. A publisher or a test passes its own.</summary>
public sealed record ArchiveLimits(long ArchiveBytes, long UnpackedBytes, long FileBytes, int Entries)
{
    public static ArchiveLimits Default { get; } = new(CourseArchive.MaxArchiveBytes, CourseArchive.MaxUnpackedBytes, CourseArchive.MaxFileBytes, CourseArchive.MaxEntries);
}

/// <summary>
/// A course as one file: a zip that holds one folder, named by the course's id, with the course's files in it.
/// It is untrusted, so nothing it says about itself is believed: nothing is written outside the folder given, only plain files
/// and folders are taken, and sizes are counted while writing, never read from the archive's headers.
/// The school and the publisher both unpack here, so both accept the same archives.
/// <para>
/// An archive from any zip tool on any system is taken the same: a name written with backslashes (PowerShell's Compress-Archive,
/// old Windows tools) is read as one with forward slashes and then checked like any other, folders may have their own entries
/// or none, and what a system or tool added beside the course (<see cref="CourseJunk"/>) is skipped, never written.
/// </para>
/// </summary>
public static class CourseArchive
{
    /// <summary>Our largest course with its audio is about 50 MB (1,760 spoken lines of about 26 KB).</summary>
    public const long MaxArchiveBytes = 256L * 1024 * 1024;

    /// <summary>Audio hardly shrinks in a zip, so this is the archive's limit twice over.</summary>
    public const long MaxUnpackedBytes = 512L * 1024 * 1024;

    /// <summary>A line's audio is tens of kilobytes, a picture or a lesson far below this.</summary>
    public const long MaxFileBytes = 16L * 1024 * 1024;

    /// <summary>Files and folders together. Our largest course has about 2,100 with its audio.</summary>
    public const int MaxEntries = 20_000;

    public const int MaxPathLength = 200;

    private const int UnixTypeMask = 0xF000;
    private const int UnixFile = 0x8000;
    private const int UnixFolder = 0x4000;

    /// <summary>
    /// The name of the archive's top folder, read from the first entry that is not junk. Null when the file can't be read as a zip or
    /// names no course id. Nothing is checked or written: it only tells where to unpack, and <see cref="Unpack(string, string, ArchiveLimits?)"/> decides.
    /// </summary>
    public static string? CourseId(string archiveFile)
    {
        try
        {
            using var zip = ZipFile.OpenRead(archiveFile);
            return zip.Entries.Select(entry => Parts(entry.FullName)).FirstOrDefault(parts => !CourseJunk.IsIn(parts))?[0] is { } top && CourseIds.IsPlain(top) ? top : null;
        }
        catch (Exception e) when (e is InvalidDataException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return null;
        }
    }

    public static UnpackedCourse Unpack(string archiveFile, string into, ArchiveLimits? limits = null)
    {
        try
        {
            using var file = File.OpenRead(archiveFile);
            return Unpack(file, into, limits);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Refused($"The archive can't be opened: {e.Message}");
        }
    }

    /// <summary>
    /// Never throws for what is wrong with the archive: it is refused with the reason.
    /// Whatever was written before a refusal is left in <paramref name="into"/> for the caller to delete.
    /// </summary>
    /// <param name="archive">Must be seekable: a zip is read from its end.</param>
    /// <param name="into">A folder that is new or empty. The course's folder is made inside it.</param>
    /// <param name="limits">Null for the school's limits.</param>
    public static UnpackedCourse Unpack(Stream archive, string into, ArchiveLimits? limits = null)
    {
        limits ??= ArchiveLimits.Default;
        try
        {
            if (archive.Length > limits.ArchiveBytes) return Refused($"The archive is larger than {Megabytes(limits.ArchiveBytes)}.");

            Directory.CreateDirectory(into);
            if (Directory.EnumerateFileSystemEntries(into).Any()) return Refused("The folder to unpack into isn't empty.");

            using var zip = new ZipArchive(archive, ZipArchiveMode.Read, leaveOpen: true);
            return Unpack(zip, Path.GetFullPath(into), limits);
        }
        catch (InvalidDataException)
        {
            return Refused("The file isn't a zip archive, or it is damaged.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            return Refused($"The archive can't be unpacked: {e.Message}");
        }
    }

    private static UnpackedCourse Unpack(ZipArchive zip, string root, ArchiveLimits limits)
    {
        if (zip.Entries.Count == 0) return Refused("The archive is empty.");
        if (zip.Entries.Count > limits.Entries) return Refused($"The archive holds more than {limits.Entries} files.");

        string? course = null;
        long total = 0;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var buffer = new byte[81920];
        foreach (var entry in zip.Entries)
        {
            // A backslash is a separator to the tools that write one, and nothing a course's file is ever named with.
            var name = entry.FullName.Replace('\\', '/');
            // Junk is never written, so whatever it says about itself does not matter.
            if (CourseJunk.IsIn(Parts(name))) continue;
            if (NameProblem(name) is { } wrong) return Refused($"'{Shown(name)}' {wrong}");

            var isFolder = name.EndsWith('/');
            var type = (entry.ExternalAttributes >> 16) & UnixTypeMask;
            // Zero is an archive made where files have no such type. A link, a device, or a pipe says so here.
            if (type != 0 && type != (isFolder ? UnixFolder : UnixFile)) return Refused($"'{name}' is a link or a special file. A course holds only plain files and folders.");
            if (entry.IsEncrypted) return Refused($"'{name}' is encrypted.");

            var parts = Parts(name);
            course ??= parts[0];
            if (parts[0] != course || (parts.Length == 1 && !isFolder)) return Refused("The archive must hold one folder, named by the course's id, with the course's files in it.");
            if (!seen.Add(name.TrimEnd('/'))) return Refused($"'{name}' is in the archive twice.");

            var target = Path.GetFullPath(Path.Combine([root, .. parts]));
            if (!target.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.Ordinal)) return Refused($"'{name}' would be written outside the course's folder.");

            if (isFolder)
            {
                Directory.CreateDirectory(target);
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            // A file where a folder of the archive already is, or the reverse, never replaces anything: the file must be new.
            using var from = entry.Open();
            using var to = new FileStream(target, FileMode.CreateNew, FileAccess.Write);
            long size = 0;
            int read;
            while ((read = from.Read(buffer, 0, buffer.Length)) > 0)
            {
                size += read;
                total += read;
                if (size > limits.FileBytes) return Refused($"'{name}' is larger than {Megabytes(limits.FileBytes)}.");
                if (total > limits.UnpackedBytes) return Refused($"The course is larger than {Megabytes(limits.UnpackedBytes)} unpacked.");
                to.Write(buffer, 0, read);
            }
        }

        if (course is null) return Refused("The archive holds no course.");

        return CourseIds.IsPlain(course)
            ? new UnpackedCourse(Path.Combine(root, course), null)
            : Refused($"The archive's folder '{course}' is not a course id: it {CourseIds.Rule}.");
    }

    private static string[] Parts(string name) => name.Replace('\\', '/').TrimEnd('/').Split('/');

    /// <summary>Expects backslashes already replaced by slashes. Null for a plain relative path that stays where it is put.</summary>
    private static string? NameProblem(string name)
    {
        if (name.Length == 0 || name.Length > MaxPathLength) return $"has a name that is empty or longer than {MaxPathLength} characters.";
        if (name.Any(c => char.IsControl(c) || c is ':')) return "has a colon or a control character in its name.";
        if (name[0] == '/') return "is an absolute path.";

        if (Parts(name).Any(part => part.Length == 0 || part is "." or "..")) return "leaves the course's folder, or has an empty name in its path.";
        return null;
    }

    /// <summary>Safe to show in a message: no control characters, and a bounded length.</summary>
    private static string Shown(string name) => new([.. name.Take(MaxPathLength).Select(c => char.IsControl(c) ? '?' : c)]);

    private static string Megabytes(long bytes) => $"{bytes / (1024 * 1024)} MB";

    private static UnpackedCourse Refused(string problem) => new(null, problem);
}
