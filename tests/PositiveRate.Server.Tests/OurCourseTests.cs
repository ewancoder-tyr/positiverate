using System.Text.Json.Nodes;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>
/// Our own courses as the school reads them: C172 PPL: First Solo, C172 PPL: Visual navigation, C172 PPL: Extreme conditions, and C172 PPL: Advanced.
/// The rules of our courses hold for each. What any course must be is tested with the course reader (PositiveRate.Courses.Tests).
/// </summary>
public class OurCourseTests
{
    private static readonly CoursePackage Main = TestSchool.Course;

    public static TheoryData<string> Ours => [.. TestSchool.OurCourses.Keys];

    private static CoursePackage Course(string id) => TestSchool.OurCourses[id];

    [Theory]
    [InlineData(TestSchool.CourseId, "C172 PPL: First Solo", 7)]
    [InlineData(TestSchool.NavigationCourseId, "C172 PPL: Visual navigation", 3)]
    [InlineData(TestSchool.InstrumentCourseId, "C172 IFR: Instrument flying (WIP)", 6)]
    [InlineData(TestSchool.ExtremeCourseId, "C172 PPL: Extreme conditions", 1)]
    [InlineData(TestSchool.AdvancedCourseId, "C172 PPL: Advanced", 8)]
    public void The_shipped_syllabus_fits_together(string id, string title, int stages)
    {
        var course = Course(id);
        var curriculum = course.Curriculum;

        Assert.Equal(title, course.Manifest.Title);
        Assert.Equal(stages, curriculum.Course.Stages.Count);
        Assert.Equal([.. Enumerable.Range(1, stages)], curriculum.Course.Stages.Select(s => s.Number));
        Assert.Equal("1.1", curriculum.Lessons[0].Code);
        Assert.Equal(curriculum.Lessons.Count, curriculum.Lessons.Select(l => l.Id).Distinct().Count());
        Assert.Equal(course.All.Count(e => e.AlternativeOf is null), curriculum.Lessons.Concat(curriculum.Practice).Count(l => l.IsFlown));
        Assert.All(curriculum.Course.Stages, stage => Assert.Contains(curriculum.Lessons, l => l.Stage == stage.Number));
    }

    [Fact]
    public void Our_courses_are_listed_in_the_order_they_state()
    {
        var listed = new CourseLibrary(TestSchool.CoursesDir).Listed.Select(c => c.Id).ToList();

        Assert.Equal([TestSchool.CourseId, TestSchool.NavigationCourseId, TestSchool.InstrumentCourseId, TestSchool.ExtremeCourseId], listed);
    }

    /// <summary>Nothing of what left one course for another is still in the first: no two of our courses share a lesson or an exercise.</summary>
    [Fact]
    public void Our_courses_share_no_lesson_and_no_exercise()
    {
        var courses = TestSchool.OurCourses.Values.ToList();
        foreach (var (one, other) in courses.SelectMany((one, i) => courses.Skip(i + 1).Select(other => (one, other))))
        {
            Assert.Empty(Lessons(one).Intersect(Lessons(other)));
            Assert.Empty(one.All.Select(e => e.ExerciseId).Intersect(other.All.Select(e => e.ExerciseId)));
        }

        Assert.Empty(Course(TestSchool.AdvancedCourseId).Curriculum.Practice);
        Assert.Empty(Course(TestSchool.ExtremeCourseId).Curriculum.Practice);
        Assert.Empty(Course(TestSchool.NavigationCourseId).Curriculum.Practice);
        Assert.Empty(Course(TestSchool.InstrumentCourseId).Curriculum.Practice);

        static IEnumerable<string> Lessons(CoursePackage course) =>
            course.Curriculum.Lessons.Concat(course.Curriculum.Practice).Where(l => l.Kind != LessonKind.Milestone).Select(l => l.Id);
    }

    /// <summary>
    /// The Cessna 172 checklists are written in the checklists app, and each course carries its own copy: a course is a whole package, so the
    /// copy is kept true to the app's library here and not by a reference. After a change there: <c>node dev/courses/sync-checklists.mjs</c>.
    /// </summary>
    [Theory]
    [InlineData(TestSchool.CourseId, "quick", "full")]
    [InlineData(TestSchool.NavigationCourseId, "quick", "full")]
    [InlineData(TestSchool.InstrumentCourseId, "quick", "full")]
    [InlineData(TestSchool.ExtremeCourseId, "procedures")]
    [InlineData(TestSchool.AdvancedCourseId, "quick", "full")]
    public void Our_courses_carry_the_checklists_apps_checklists_unchanged(string id, params string[] checklists)
    {
        var library = Path.Combine(TestSchool.CoursesDir, "..", "checklists", "library", "c172s");
        var carried = JsonNode.Parse(File.ReadAllText(Path.Combine(Course(id).Folder, "checklists.json")))!["checklists"]!.AsArray();

        Assert.Equal(checklists, carried.Select(c => c!["id"]!.GetValue<string>()));
        Assert.All(carried, c => Assert.True(JsonNode.DeepEquals(c, JsonNode.Parse(File.ReadAllText(Path.Combine(library, $"{c!["id"]}.json")))),
            $"The checklist '{c!["id"]}' of {id} differs from the library's. Run: node dev/courses/sync-checklists.mjs"));
    }

    [Fact]
    public void Practice_lessons_stand_beside_the_course_and_are_no_part_of_its_order()
    {
        var practice = Main.Curriculum.Practice;

        Assert.NotEmpty(practice);
        Assert.All(practice, l => Assert.True(l.IsFlown && l.Stage == 0 && l.Code.StartsWith('P')));
        Assert.Empty(practice.Select(l => l.Id).Intersect(Main.Curriculum.Lessons.Select(l => l.Id)));
        Assert.True(Main.Curriculum.Has(practice[0].Id));
    }

    /// <summary>What the engine leaves to a course, and our own courses keep: every stage ends on a milestone, every section names its theory, every flown lesson has its short theory.</summary>
    [Theory]
    [MemberData(nameof(Ours))]
    public void Our_course_keeps_its_own_house_rules(string id)
    {
        var ours = Course(id).Curriculum;
        Assert.All(ours.Course.Stages, stage => Assert.Equal(LessonKind.Milestone, ours.Lessons.Last(l => l.Stage == stage.Number).Kind));
        Assert.All(ours.Course.Stages, stage => Assert.Equal($"milestone-{stage.Number:00}", ours.Lessons.Last(l => l.Stage == stage.Number).Id));
        Assert.All(ours.Course.Stages.SelectMany(s => s.Sections), section => Assert.NotEmpty(section.Theory));
        Assert.All(ours.Lessons.Concat(ours.Practice).Where(l => l.IsFlown), lesson => Assert.NotNull(lesson.InBrief));
    }

    /// <summary>
    /// Fourteen Navigraph lessons, with 7 and 8 (takeoff, landings) read together as they share one video, and 13 and 14 (the cross-country
    /// and the solo cross-country) as they lead to one flight: 1 to 10, up to the first solo, in First Solo and 11 to 14 in Visual navigation. Instrument flying reads the three lessons of Navigraph's Instrument Flying course and the full procedure VOR approach, the RNP LNAV approach, and the RNP LPV approach of its IFR Approaches course. Advanced has none left. Extreme conditions reads the FAA's handbook and no Navigraph lesson.
    /// No lesson is built on a reading of another course.
    /// </summary>
    [Theory]
    [InlineData(TestSchool.CourseId, 9)]
    [InlineData(TestSchool.NavigationCourseId, 3)]
    [InlineData(TestSchool.InstrumentCourseId, 6)]
    [InlineData(TestSchool.ExtremeCourseId, 0)]
    [InlineData(TestSchool.AdvancedCourseId, 0)]
    public void Every_Navigraph_lesson_is_read_before_the_lessons_built_on_it(string id, int readings)
    {
        var lessons = Course(id).Curriculum.Lessons;
        var study = lessons.Where(l => l.Kind == LessonKind.Study).ToList();

        Assert.Equal(readings, study.Count(l => l.Study!.Source == "Navigraph Academy"));
        Assert.All(study, l => Assert.NotEmpty(l.Study!.Then));
        Assert.Equal(study.SelectMany(l => l.Study!.Then).Count(), study.SelectMany(l => l.Study!.Then).Distinct().Count());
        Assert.All(study, l => Assert.All(l.Study!.Then, then => Assert.True(lessons.ToList().FindIndex(x => x.Id == then) > lessons.ToList().FindIndex(x => x.Id == l.Id), $"{then} comes before {l.Id}.")));
    }

    [Fact]
    public void A_milestone_with_an_exam_names_one_the_course_has()
    {
        Assert.NotNull(Main.FindExam(Main.Curriculum.Lessons.First(l => l.Kind == LessonKind.Milestone).Exam!));
    }

    /// <summary>
    /// Each of our courses carries its recorded voices itself: one folder a voice under its voice folder, holding only audio
    /// of lines the course says, so a course downloaded from the catalog sounds as it does in a checkout. Whatever the uk voice has, the us voice has.
    /// What Piper spoke for a course lies in its fallback folder, never in a voice.
    /// </summary>
    [Theory]
    [MemberData(nameof(Ours))]
    public void Our_courses_carry_their_recorded_voices_and_nothing_else_in_them(string id)
    {
        var folder = TestSchool.OurCourses[id].Folder;
        var course = CourseReader.Read(folder).Course!;
        var names = CourseLines.Names(course, EngineLines.All);

        var check = CourseVoiceFolder.Check(folder, names);
        Assert.Null(check.Wrong);
        Assert.Empty(check.Strays);
        // Two recorded voices, and the one a published course comes with.
        Assert.Equal(["uk", "us"], course.Voices.Select(voice => voice.Id));
        Assert.Equal("us", course.Manifest.DefaultVoice);
        Assert.Contains(course.Voices, voice => voice.Id == course.Manifest.DefaultVoice);
        Assert.All(course.Voices, voice => Assert.NotEqual(voice.Id, voice.Label));
        string[] Said(string voice) => [.. Directory.GetFiles(CourseVoices.Folder(folder, voice), "*" + LineAudio.Extension).Select(Path.GetFileName).Order(StringComparer.Ordinal)!];
        Assert.Empty(Said("uk").Except(Said("us")));
        var fallback = Path.Combine(folder, LineAudio.FallbackFolder);
        if (Directory.Exists(fallback)) Assert.All(Directory.GetFiles(fallback), file => Assert.Contains(Path.GetFileNameWithoutExtension(file), names));
    }
}
