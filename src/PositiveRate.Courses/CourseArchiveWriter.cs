using System.IO.Compression;

namespace PositiveRate.Courses;

/// <summary>
/// Writes a course folder as the archive a school takes (<see cref="CourseArchive"/>): one top folder named by the course's id, plain files,
/// forward slashes, sorted by name. Audio and pictures are stored uncompressed, since they hardly shrink.
/// Junk (<see cref="CourseJunk"/>) is not packed, and a link is never followed or packed.
/// The publisher and a school's Export both write here, so an exported course is what "Add a course" and the catalog take.
/// </summary>
public static class CourseArchiveWriter
{
    private static readonly string[] AlreadySmall = [LineAudio.Extension, LineAudio.OpusExtension, ".png", ".jpg", ".jpeg", ".webp"];

    /// <param name="folder">The course's folder, named by its id.</param>
    /// <param name="archive">Must not exist.</param>
    /// <param name="written">The time every entry carries.</param>
    public static void Write(string folder, string archive, DateTimeOffset written)
    {
        using var file = new FileStream(archive, FileMode.CreateNew, FileAccess.Write);
        Write(folder, file, written);
    }

    /// <param name="folder">The course's folder, named by its id.</param>
    /// <param name="archive">Left open.</param>
    /// <param name="written">The time every entry carries.</param>
    public static void Write(string folder, Stream archive, DateTimeOffset written)
    {
        var root = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
        using var zip = new ZipArchive(archive, ZipArchiveMode.Create, leaveOpen: true);
        foreach (var (file, name) in Files(root, root.Name).OrderBy(f => f.Name, StringComparer.Ordinal))
        {
            var level = AlreadySmall.Contains(file.Extension, StringComparer.OrdinalIgnoreCase) ? CompressionLevel.NoCompression : CompressionLevel.Optimal;
            var entry = zip.CreateEntry(name, level);
            entry.LastWriteTime = written;
            using var from = file.OpenRead();
            using var to = entry.Open();
            from.CopyTo(to);
        }
    }

    /// <summary>Each file with its name in the archive. Links and junk are skipped, with everything under them.</summary>
    private static IEnumerable<(FileInfo File, string Name)> Files(DirectoryInfo folder, string within)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos())
        {
            if (CourseJunk.Is(entry.Name) || (entry.Attributes & FileAttributes.ReparsePoint) != 0 || entry.LinkTarget is not null) continue;

            var name = $"{within}/{entry.Name}";
            if (entry is FileInfo file) yield return (file, name);
            else if (entry is DirectoryInfo sub) foreach (var inside in Files(sub, name)) yield return inside;
        }
    }
}
