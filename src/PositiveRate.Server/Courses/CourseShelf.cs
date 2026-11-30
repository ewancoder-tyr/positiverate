namespace PositiveRate.Server;

/// <summary>One installed course as a student sees it in a list.</summary>
/// <param name="Lessons">The lessons of the course, without the practice beside it.</param>
/// <param name="Done">How many of those the student has done.</param>
/// <param name="Place">Which of the school's course folders the course lies in (<see cref="CoursePlaces"/>).</param>
/// <param name="Duplicate">A second copy of the course in the other folder, which is not taught. Null when there is only this one.</param>
/// <param name="Covered">The copy in the read-only folder that this one stands in for, which Remove hides too. Null when there is none.</param>
/// <param name="CompletedAt">When the student finished the course: the day its last lesson was done, once every lesson is. Null until then.</param>
/// <param name="Mastery">
/// Where a completed course stands on the mastery ladder: as far as its least-practiced flown lesson, so the weakest stage. Null until the
/// course is completed, and for a course with no lesson that has a ladder.
/// </param>
public sealed record CourseSummary(
    CourseManifest Manifest, int Stages, int Lessons, int Done, string Place, CourseCopy? Duplicate = null, CourseCopy? Covered = null,
    DateTimeOffset? CompletedAt = null, MasteryStanding? Mastery = null);

/// <summary>
/// The courses of this school for one student. Active is the one they are taking now, null only when none is installed.
/// Folders are the school's course folders: the main one, and the additional one when it is set. Hidden are the courses of a read-only
/// folder that the student removed, which can be shown again.
/// </summary>
public sealed record CoursesResponse(string? Active, IReadOnlyList<CourseSummary> Courses, IReadOnlyList<RefusedFolder> Refused, IReadOnlyList<CourseFolder> Folders, IReadOnlyList<HiddenCourse> Hidden);

public sealed class CourseShelf(CourseLibrary library, ShownCourses shown, IStudentStore store, StudentService student, MasteryService mastery)
{
    public CoursesResponse For(string userId) =>
        new(student.ActiveCourse(userId), [.. shown.All.Select(course => Summary(userId, course))], library.Refused, library.Folders, library.Hidden);

    /// <exception cref="NotFoundException">No such course is installed.</exception>
    public SyllabusResponse Syllabus(string courseId)
    {
        var course = library.Require(courseId);
        return new SyllabusResponse(course.Manifest, course.Curriculum.Course, course.Curriculum.Lessons, course.Curriculum.Practice, course.All, course.Checklists, course.Reference, course.Theory.Count > 0 ? course.Theory : null);
    }

    private CourseSummary Summary(string userId, CoursePackage course)
    {
        var done = store.DoneLessons(userId, course.Id);
        var lessons = course.Curriculum.Lessons;
        var doneCount = lessons.Count(l => done.ContainsKey(l.Id));
        var completed = lessons.Count > 0 && doneCount == lessons.Count;
        return new CourseSummary(
            course.Manifest, course.Curriculum.Course.Stages.Count, lessons.Count, doneCount, library.PlaceOf(course.Id) ?? CoursePlaces.Main,
            library.Duplicate(course.Id), library.Covered(course.Id),
            completed ? lessons.Max(l => done[l.Id]) : null,
            completed ? MasteryOf(userId, course) : null);
    }

    /// <summary>The lowest standing among the course's lessons that have a ladder: flown, graded, and not marked as having no levels above a pass.</summary>
    private MasteryStanding? MasteryOf(string userId, CoursePackage course)
    {
        var laddered = course.Curriculum.Lessons.Where(l => l.IsFlown && course.Find(l.Id) is { NoLadder: false }).Select(l => l.Id).ToList();
        if (laddered.Count == 0) return null;
        var standings = mastery.Of(userId, course.Id);
        // A lesson flown in several ways stands where its best way stands.
        var byLesson = standings.GroupBy(s => course.Curriculum.LessonOf(s.Key))
            .ToDictionary(g => g.Key, g => g.MaxBy(s => (s.Value.Level, s.Value.Captain)).Value);
        var each = laddered.Select(id => byLesson.GetValueOrDefault(id) ?? new MasteryStanding(0, false)).ToList();
        return new MasteryStanding(each.Min(m => m.Level), each.All(m => m.Captain));
    }
}
