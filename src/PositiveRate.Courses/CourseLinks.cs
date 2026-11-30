namespace PositiveRate.Courses;

/// <summary>
/// A course folder holds only plain files and folders. A symbolic link in it could point anywhere on the student's disk, and the school
/// serves a course's pictures and audio, so a course with a link anywhere inside is refused before any of it is read.
/// The folder itself may be reached through a link (a checkout can be): only what is inside it is checked.
/// </summary>
public static class CourseLinks
{
    /// <summary>The first link found, as a path within the folder. Null when there is none.</summary>
    public static string? First(string folder) => First(new DirectoryInfo(folder), "");

    private static string? First(DirectoryInfo folder, string within)
    {
        if (!folder.Exists) return null;

        foreach (var entry in folder.EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal))
        {
            var path = within + entry.Name;
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0 || entry.LinkTarget is not null) return path;
            if (entry is DirectoryInfo sub && First(sub, path + "/") is { } inside) return inside;
        }

        return null;
    }
}
