namespace PositiveRate.Publishing;

/// <summary>
/// What the catalog takes, given what it already has: a course it has never had, or a version above the latest one it has of that course.
/// A course stays what it was first published as, ours or somebody's.
/// </summary>
public static class CatalogRules
{
    /// <summary>Why this course can't be added to the catalog as it stands. Null when it can.</summary>
    /// <param name="official">Whether it is being published as the school's own.</param>
    public static string? Problem(CatalogIndex index, CourseManifest course, bool official)
    {
        if (index.Latest(course.Id) is not { } latest) return null;

        if (course.Version <= latest.Version)
            return $"The catalog already has version {latest.Version} of '{course.Id}', and this is version {course.Version}. Raise \"version\" in manifest.json above {latest.Version} to publish a change.";
        if (official != latest.Official)
            return latest.Official
                ? $"'{course.Id}' is in the catalog as one of the school's own courses. A new version of it is published as official too."
                : $"'{course.Id}' is in the catalog as a community course. A new version of it can't be published as official.";
        return null;
    }
}
