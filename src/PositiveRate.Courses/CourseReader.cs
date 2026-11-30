using System.Text.Json;

namespace PositiveRate.Courses;

public sealed record RefusedCourse(string Folder, string Problem);

/// <summary>Exactly one of the two is set.</summary>
public sealed record CourseReading(CoursePackage? Course, RefusedCourse? Refused);

/// <summary>
/// The one way to read a course folder. A course is untrusted: whatever is wrong with it refuses that course with the reason,
/// and never throws at the caller. The school and anything that publishes or edits courses read here, so "it was accepted"
/// means the same everywhere.
/// </summary>
public static class CourseReader
{
    /// <param name="folder">The course's folder, named by the course's id.</param>
    public static CourseReading Read(string folder)
    {
        try
        {
            return new CourseReading(new CoursePackage(folder), null);
        }
        catch (Exception e) when (e is InvalidDataException or JsonException or IOException or UnauthorizedAccessException)
        {
            return new CourseReading(null, new RefusedCourse(Path.GetFileName(folder), e.Message));
        }
#pragma warning disable CA1031 // A course comes from someone else: whatever is wrong with it, even what nobody thought of, refuses that course and never stops the school.
        catch (Exception e)
        {
            return new CourseReading(null, new RefusedCourse(Path.GetFileName(folder), $"The course can't be read ({e.GetType().Name}): {e.Message}"));
        }
#pragma warning restore CA1031
    }
}
