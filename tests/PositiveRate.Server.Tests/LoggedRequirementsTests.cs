using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>
/// The hours the logbook counts toward are the pilot's: with no course chosen every different requirement is shown once, counted from all the
/// flying; a course by itself shows what it asks, counted from the flying in it.
/// </summary>
public class LoggedRequirementsTests
{
    private const string Rule = "14 CFR 61.109(a)";

    private static CourseRequirement Hours(string id, double hours, string counts = "all", string? source = Rule, string? note = null, string? label = null) =>
        new(id, label ?? $"Label of {id}", hours, null, counts, source, note);

    private static LogEntry Line(string course, double hours, bool solo = false, int landings = 0) =>
        new($"{course}-{hours}-{solo}", course, "lesson", "Lesson", true, "C172", 0, null, null, hours * 3600, hours * 3600, landings, 0, 0, false, false, "flight", hours * 3600, solo);

    private static readonly LogEntry[] Flown = [Line("first", 2), Line("first", 1, solo: true, landings: 3), Line("second", 4), Line("none", 8, landings: 2), Line("gone", 16, solo: true)];

    private static IReadOnlyList<RequirementProgress> All(params (string, IReadOnlyList<CourseRequirement>?)[] courses) => LoggedRequirements.OfAll(courses, Flown);

    [Fact]
    public void Courses_that_ask_for_the_same_are_shown_once_and_counted_from_all_the_flying()
    {
        CourseRequirement[] asked = [Hours("total", 40), Hours("dual", 20, "dual"), Hours("solo", 10, "solo")];

        var panel = All(("first", asked), ("none", null), ("second", asked));

        Assert.Equal(["total", "dual", "solo"], panel.Select(r => r.Id));
        // Every line counts, also those flown in a course that asks for nothing and in one that is no longer installed.
        Assert.Equal([31, 14, 17], panel.Select(r => r.Done));
        Assert.Equal([40, 20, 10], panel.Select(r => r.Required));
    }

    [Fact]
    public void A_course_by_itself_shows_what_it_asks_counted_from_its_own_flying()
    {
        CourseRequirement[] asked = [Hours("total", 40), Hours("solo", 10, "solo", note: "The solo check ride.")];

        var course = LoggedRequirements.OfCourse("first", "First", asked, Flown)!;

        Assert.Equal(("first", "First"), (course.CourseId, course.Title));
        Assert.Equal([3, 1], course.Items.Select(r => r.Done));
        Assert.Equal("The solo check ride.", course.Items[1].Note);
    }

    [Fact]
    public void A_course_that_asks_for_nothing_has_no_panel_and_adds_nothing_to_the_one_for_all()
    {
        Assert.Null(LoggedRequirements.OfCourse("none", "None", null, Flown));
        Assert.Null(LoggedRequirements.OfCourse("none", "None", [], Flown));
        Assert.Empty(All(("none", null), ("first", [])));
    }

    [Fact]
    public void Courses_that_ask_for_different_things_each_have_their_line()
    {
        var panel = All(
            ("first", [Hours("total", 40), Hours("solo", 10, "solo")]),
            // Another amount, another source, and landings where the first asks for hours: three more requirements, one of them under an id the first has too.
            ("second", [Hours("total", 35, source: "14 CFR 141, appendix B"), Hours("solo", 10, "solo", source: null), new CourseRequirement("night", "Night landings", null, 10, "all", Rule)]));

        Assert.Equal(["total", "solo", "second/total", "second/solo", "night"], panel.Select(r => r.Id));
        Assert.Equal([40, 10, 35, 10, 10], panel.Select(r => r.Required));
        Assert.Equal(["hours", "hours", "hours", "hours", "landings"], panel.Select(r => r.Unit));
        Assert.Equal(5, panel[4].Done);
    }

    [Fact]
    public void A_shared_requirement_takes_the_first_courses_label_and_keeps_a_note_only_where_all_say_the_same()
    {
        var panel = All(
            ("first", [Hours("total", 40, note: "This course fills only a part of them.", label: "Total flight time"), Hours("dual", 20, "dual", note: "The school is the instructor.")]),
            ("second", [Hours("all", 40, label: "Total time"), Hours("dual", 20, "dual", note: "The school is the instructor.")]));

        Assert.Equal(["total", "dual"], panel.Select(r => r.Id));
        Assert.Equal("Total flight time", panel[0].Label);
        Assert.Null(panel[0].Note);
        Assert.Equal("The school is the instructor.", panel[1].Note);
    }
}
