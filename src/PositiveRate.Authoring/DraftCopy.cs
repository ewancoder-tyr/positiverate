namespace PositiveRate.Authoring;

/// <summary>
/// Copies a whole course folder, its voices included. Junk is skipped and a link is never followed, as when a course is packed
/// (<see cref="CourseArchiveWriter"/>).
/// </summary>
public static class DraftCopy
{
    public static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var entry in new DirectoryInfo(from).EnumerateFileSystemInfos())
        {
            if (CourseJunk.Is(entry.Name) || (entry.Attributes & FileAttributes.ReparsePoint) != 0 || entry.LinkTarget is not null) continue;

            var target = Path.Combine(to, entry.Name);
            if (entry is FileInfo file) file.CopyTo(target);
            else Copy(entry.FullName, target);
        }
    }
}
