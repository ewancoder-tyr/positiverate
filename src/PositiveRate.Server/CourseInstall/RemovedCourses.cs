using System.Globalization;

namespace PositiveRate.Server;

/// <summary>
/// A removed or replaced course folder is not deleted but moved into <see cref="Folder"/> inside the same courses folder, so a wrong
/// press loses nothing at once: neither a voice added to the course nor, in a checkout, uncommitted working files. Each goes into a
/// folder named by the time, the course, and its version, keeping its own name, so putting it back is moving it up and rescanning.
/// Only the last few are kept (<see cref="Kept"/>). The school never reads a folder whose name begins with a dot, so nothing kept
/// here is a course.
/// </summary>
public static class RemovedCourses
{
    public const string Folder = ".removed";

    /// <summary>Per courses folder. A course with its audio is some 50 MB.</summary>
    public const int Kept = 3;

    /// <summary>Moves a course folder aside, then deletes the oldest ones beyond <see cref="Kept"/>.</summary>
    /// <param name="version">The course's version, when the school could read it.</param>
    /// <returns>Where the folder is now.</returns>
    /// <exception cref="IOException">The folder could not be moved.</exception>
    public static string Keep(string courseFolder, int? version, DateTimeOffset at)
    {
        var id = Path.GetFileName(courseFolder);
        var kept = Path.Combine(Path.GetDirectoryName(courseFolder)!, Folder);
        // A link here would have the course moved to wherever it points, and old folders deleted there.
        if (new DirectoryInfo(kept) is { Exists: true, LinkTarget: not null }) throw new IOException($"'{kept}' is a link, and the school keeps removed courses only in a real folder. Delete the link.");

        // The time first, so the names are in the order the courses were removed in.
        var name = $"{at.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture)}-{id}" + (version is { } v ? $"-v{v}" : "");
        var slot = Path.Combine(kept, name);
        for (var again = 2; Directory.Exists(slot); again++) slot = Path.Combine(kept, $"{name}-{again}");

        Directory.CreateDirectory(slot);
        var moved = Path.Combine(slot, id);
        Directory.Move(courseFolder, moved);
        Forget(kept);
        return moved;
    }

    /// <summary>One that can't be deleted now is left for the next time.</summary>
    private static void Forget(string kept)
    {
        foreach (var old in Directory.GetDirectories(kept).OrderDescending(StringComparer.Ordinal).Skip(Kept))
        {
            try
            {
                // A link is deleted as a link: nothing it points to is touched.
                if (new DirectoryInfo(old).LinkTarget is not null) Directory.Delete(old);
                else Directory.Delete(old, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
    }
}
