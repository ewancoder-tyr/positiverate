namespace PositiveRate.Server;

/// <summary>
/// The installed courses a student sees, in the order a list shows them. A course that says of itself that it is unfinished (WIP) is passed
/// over: it stays installed and readable, but no list names it and no student is put in it. The one exception is a trial
/// from the constructor, which starts unfinished and which its author must be able to fly.
/// </summary>
public sealed class ShownCourses(CourseLibrary library, CourseTrials trials)
{
    public IEnumerable<CoursePackage> All => library.Listed.Where(course => Shows(course.Id));

    /// <summary>Whether the course is installed and shown.</summary>
    public bool Shows(string courseId) => library.Find(courseId) is { } course && (!course.Manifest.Unfinished || trials.IsTrial(courseId));
}
