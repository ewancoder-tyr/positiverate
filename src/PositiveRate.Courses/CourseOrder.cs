namespace PositiveRate.Courses;

/// <summary>
/// The one order courses are listed in, installed and in the catalog alike: an author's courses together, among them those that
/// state a place (<see cref="CourseManifest.Order"/>) lowest first, then the rest by title, and the id settles what is left.
/// A place means something only among one author's courses, so no course can put itself ahead of another author's.
/// </summary>
public static class CourseOrder
{
    /// <summary>Places are small numbers with gaps left for courses to come.</summary>
    public const int Highest = 9999;

    /// <summary>Null (no place stated) is valid.</summary>
    public static bool IsPlace(int? order) => order is null or (>= 1 and <= Highest);

    /// <summary>For courses, or whatever stands for them (a catalog entry).</summary>
    public static IOrderedEnumerable<T> Listed<T>(this IEnumerable<T> courses, Func<T, string> author, Func<T, int?> order, Func<T, string> title, Func<T, string> id) =>
        courses.OrderBy(author, StringComparer.OrdinalIgnoreCase).ThenBy(course => order(course) ?? int.MaxValue)
            .ThenBy(title, StringComparer.OrdinalIgnoreCase).ThenBy(id, StringComparer.Ordinal);

    public static IOrderedEnumerable<CoursePackage> Listed(this IEnumerable<CoursePackage> courses) =>
        courses.Listed(c => c.Manifest.Author, c => c.Manifest.Order, c => c.Manifest.Title, c => c.Id);
}
