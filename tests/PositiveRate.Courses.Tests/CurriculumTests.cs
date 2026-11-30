using PositiveRate.Grader;
using Xunit;

namespace PositiveRate.Courses.Tests;

/// <summary>The course, the lessons, and the exercises are checked against each other when a course is read.</summary>
public class CurriculumTests
{
    private static Lesson Lesson(string id, LessonKind kind = LessonKind.Ground) => new()
    {
        Id = id, Kind = kind, Title = id, Tagline = "", Briefing = "", Setup = [], Standards = [], Targets = [], Theory = [],
        Sections = [new ProcedureSection(["Do it."])], Context = new LessonContext("", []), InBrief = new LessonInBrief("", "", ""),
    };

    private static readonly Lesson End = Lesson("end", LessonKind.Milestone) with { Milestone = new LessonMilestone(["Fly."]) };

    private static Course Course(params string[] lessons) =>
        new([new CourseStage(1, "Stage", "", [new CourseSection("s", "Section", "", lessons)])], []);

    private static string Refusal(Course course, params Lesson[] lessons) =>
        Assert.Throws<InvalidDataException>(() => new Curriculum(course, lessons, [])).Message;

    [Fact]
    public void Lessons_are_numbered_by_section_and_position()
    {
        var curriculum = new Curriculum(Course("a", "b", "end"), [Lesson("a"), Lesson("b"), End], []);

        Assert.Equal(["1.1", "1.2", "1.3"], curriculum.Lessons.Select(l => l.Code));
        Assert.Equal("s", curriculum.Lessons[0].Section);
    }

    [Fact]
    public void Mistakes_are_refused_with_a_message_that_names_them()
    {
        Assert.Contains("'missing', which doesn't exist", Refusal(Course("missing")), StringComparison.Ordinal);
        Assert.Contains("'a' is placed twice", Refusal(Course("a", "a"), Lesson("a")), StringComparison.Ordinal);
        Assert.Contains("'b' is in no section", Refusal(Course("a"), Lesson("a"), Lesson("b")), StringComparison.Ordinal);
        Assert.Contains("'a' is flown but has no exercise", Refusal(Course("a"), Lesson("a", LessonKind.Maneuver)), StringComparison.Ordinal);
    }

    [Fact]
    public void A_study_lesson_comes_before_the_lessons_it_prepares_for()
    {
        static Lesson Study(params string[] then) =>
            Lesson("read", LessonKind.Study) with { Study = new LessonStudy("Somewhere", "A page", [new StudyLink("Page", "https://example.test/1")], ["One thing."], then) };

        Assert.Equal(3, new Curriculum(Course("read", "a", "end"), [Study("a"), Lesson("a"), End], []).Lessons.Count);
        Assert.Contains("prepares for 'a', which comes before it", Refusal(Course("a", "read"), Study("a"), Lesson("a")), StringComparison.Ordinal);
        Assert.Contains("prepares for 'b', which isn't in the course", Refusal(Course("read", "a"), Study("b"), Lesson("a")), StringComparison.Ordinal);
        Assert.Contains("'read' is a study lesson with nothing to open", Refusal(Course("read"), Lesson("read", LessonKind.Study)), StringComparison.Ordinal);
        Assert.Contains("'a' sends the student elsewhere", Refusal(Course("a"), Study() with { Id = "a", Kind = LessonKind.Ground }), StringComparison.Ordinal);
    }

    [Fact]
    public void A_stage_needs_no_milestone_and_one_that_has_it_ends_on_it()
    {
        // A course of one lesson read on the ground, with no milestone, no theory, and no practice, is a course.
        Assert.Single(new Curriculum(Course("a"), [Lesson("a")], []).Lessons);
        Assert.Contains("Stage 1 has a milestone lesson that isn't its one last lesson", Refusal(Course("end", "a"), End, Lesson("a")), StringComparison.Ordinal);
        Assert.Contains("'end' is a milestone that doesn't say", Refusal(Course("end"), End with { Milestone = null }), StringComparison.Ordinal);
        Assert.Contains("'a' lists what the student can now do", Refusal(Course("a", "end"), End with { Id = "a", Kind = LessonKind.Ground }, End), StringComparison.Ordinal);
    }

    [Fact]
    public void A_practice_lesson_is_flown_and_placed_once()
    {
        var course = Course("a", "end") with { Practice = [new PracticeSkill("feet", "Feet", "", ["a"])] };
        Assert.Contains("'a' is placed twice", Refusal(course, Lesson("a"), End), StringComparison.Ordinal);
        var read = Course("end") with { Practice = [new PracticeSkill("feet", "Feet", "", ["a"])] };
        Assert.Contains("'a' isn't flown, so it can't be scored", Refusal(read, Lesson("a"), End), StringComparison.Ordinal);
    }

    [Fact]
    public void An_exercise_without_a_lesson_is_refused()
    {
        var exercise = Checkout.ThreeLines.Find("mock-level-10")!;

        var refusal = Assert.Throws<InvalidDataException>(() => new Curriculum(Course("a"), [Lesson("a")], [exercise])).Message;

        Assert.Contains("Exercise 'mock-level-10' has no lesson", refusal, StringComparison.Ordinal);
    }

    [Fact]
    public void A_lesson_may_be_flown_in_several_ways_each_named_by_its_variant()
    {
        var own = Checkout.ThreeLines.Find("mock-level-10")! with { ExerciseId = "a", Variant = "Steam gauges" };
        var other = own with { ExerciseId = "a-g1000", AlternativeOf = "a", Variant = "G1000" };
        var flown = Lesson("a", LessonKind.Maneuver);
        string Refusal(params ExerciseSpec[] exercises) =>
            Assert.Throws<InvalidDataException>(() => new Curriculum(Course("a"), [flown], exercises)).Message;

        var curriculum = new Curriculum(Course("a"), [flown], [own, other]);

        Assert.Equal("a", curriculum.LessonOf("a-g1000"));
        Assert.Equal("a", curriculum.Title("a-g1000"));
        Assert.Contains("'a' has several exercises, and each must name its variant", Refusal(own with { Variant = null }, other), StringComparison.Ordinal);
        Assert.Contains("'a' has the variant 'G1000' twice", Refusal(own with { Variant = "G1000" }, other), StringComparison.Ordinal);
        Assert.Contains("'a-g1000' is another way to fly 'b'", Refusal(own, other with { AlternativeOf = "b" }), StringComparison.Ordinal);
        Assert.Contains("'a' names a variant, but its lesson has no other exercise", Refusal(own), StringComparison.Ordinal);
        Assert.Contains("'a' is flown but has no exercise", Refusal(other), StringComparison.Ordinal);
    }

    [Fact]
    public void An_exam_belongs_to_exactly_one_milestone()
    {
        string Refusal(string[] exams, params Lesson[] lessons) =>
            Assert.Throws<InvalidDataException>(() => new Curriculum(Course([.. lessons.Select(l => l.Id)]), lessons, [], exams)).Message;

        Assert.Equal("exam", new Curriculum(Course("a", "end"), [Lesson("a"), End with { Exam = "exam" }], [], ["exam"]).Lessons[1].Exam);
        Assert.Contains("'a' has an exam but isn't a milestone", Refusal(["exam"], Lesson("a") with { Exam = "exam" }, End), StringComparison.Ordinal);
        Assert.Contains("names the exam 'exam', which doesn't exist", Refusal([], End with { Exam = "exam" }), StringComparison.Ordinal);
        Assert.Contains("Exam 'exam' belongs to no lesson", Refusal(["exam"], End), StringComparison.Ordinal);
    }

    [Fact]
    public void A_course_is_read_with_its_exercises_and_prompts()
    {
        Assert.Equal("test", Checkout.ThreeLines.Id);
        Assert.Equal(2, Checkout.ThreeLines.All.Count);
        Assert.Contains("Maintain straight and level for ten seconds.", Checkout.ThreeLines.Prompts);
    }
}
