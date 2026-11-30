using PositiveRate.Grader;

namespace PositiveRate.Server;

/// <summary>
/// What the logbook counts toward the hours and landings that courses ask for. The hours are the pilot's, not a course's:
/// every different requirement the installed courses state is shown once, counted from all the flying; a single course shows what it asks,
/// counted from the flying in it. Pure.
/// </summary>
public static class LoggedRequirements
{
    /// <summary>One course's requirements against the lines logged in it. Null for a course that asks for nothing.</summary>
    /// <param name="counted">The lines of every course that count toward the totals.</param>
    public static CourseRequirements? OfCourse(string courseId, string title, IReadOnlyList<CourseRequirement>? asked, IReadOnlyList<LogEntry> counted)
    {
        if (asked is not { Count: > 0 }) return null;

        var own = counted.Where(e => e.CourseId == courseId).ToList();
        return new CourseRequirements(courseId, title, [.. asked.Select(requirement => Progress(requirement.Id, requirement, requirement.Note, own))]);
    }

    /// <summary>
    /// The requirements of all the courses against every line that counts, whatever course it was flown in. Two courses ask for the same
    /// thing when the amount, the time that counts, and the source are the same: it is then shown once, under the label of the first course that
    /// states it, and with a note only where every course that states it says the same.
    /// </summary>
    /// <param name="courses">The installed courses in the order they are listed, each with what it asks for.</param>
    /// <param name="counted">The lines of every course that count toward the totals.</param>
    public static IReadOnlyList<RequirementProgress> OfAll(IEnumerable<(string CourseId, IReadOnlyList<CourseRequirement>? Asked)> courses, IReadOnlyList<LogEntry> counted)
    {
        var stated = courses.SelectMany(course => (course.Asked ?? []).Select(requirement => (course.CourseId, Requirement: requirement)))
            .GroupBy(s => (s.Requirement.Hours, s.Requirement.Landings, s.Requirement.Counts, s.Requirement.Source))
            .ToList();
        var ids = new HashSet<string>();
        return [.. stated.Select(same =>
        {
            var (courseId, first) = same.First();
            // An id means something only within its course, so two different requirements can carry the same one.
            var id = ids.Add(first.Id) ? first.Id : $"{courseId}/{first.Id}";
            ids.Add(id);
            var note = same.All(s => s.Requirement.Note == first.Note) ? first.Note : null;
            return Progress(id, first, note, counted);
        })];
    }

    private static RequirementProgress Progress(string id, CourseRequirement requirement, string? note, IReadOnlyList<LogEntry> lines)
    {
        var counting = lines.Where(e => requirement.Counts switch { "solo" => e.Solo, "dual" => !e.Solo, _ => true }).ToList();
        return requirement.Hours is { } hours
            ? new RequirementProgress(id, requirement.Label, "hours", hours, Rounding.ToTenth(counting.Sum(e => e.Seconds) / 3600), requirement.Source, note)
            : new RequirementProgress(id, requirement.Label, "landings", requirement.Landings!.Value, counting.Sum(e => e.Landings), requirement.Source, note);
    }
}
