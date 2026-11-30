namespace PositiveRate.Courses;

/// <summary>
/// What an operating system leaves in a folder, or a zip tool adds to an archive, that is no part of a course: Finder's <c>.DS_Store</c>,
/// <c>__MACOSX</c>, and <c>._name</c> files, Windows' <c>Thumbs.db</c> and <c>desktop.ini</c>, and <c>.directory</c> from Linux file managers.
/// A course zipped on any system must be taken on any other, so these are skipped the same way wherever a course is unpacked, read,
/// or packed. Nothing else is skipped: an unknown file is still refused or kept.
/// </summary>
public static class CourseJunk
{
    private static readonly string[] Names = ["__MACOSX", ".DS_Store", "Thumbs.db", "ehthumbs.db", "desktop.ini", ".directory"];

    /// <summary>Takes one name of a path, a file's or a folder's.</summary>
    public static bool Is(string name) =>
        name.StartsWith("._", StringComparison.Ordinal) || Names.Contains(name, StringComparer.OrdinalIgnoreCase);

    /// <summary>True when any part is junk, so everything under a junk folder is skipped too.</summary>
    public static bool IsIn(IEnumerable<string> parts) => parts.Any(Is);
}
