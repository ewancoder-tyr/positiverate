using Xunit;

namespace PositiveRate.Courses.Tests;

/// <summary>A course folder is read and checked alone, and a wrong one is refused with the reason.</summary>
public sealed class CoursePackageTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-courses-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private string Folder(string name, string manifest)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
        File.WriteAllText(Path.Combine(folder, "manifest.json"), manifest);
        return folder;
    }

    private const string Manifest = """{"id": "tiny", "format": 1, "version": 1, "title": "Tiny", "summary": "One lesson.", "author": "A test", "aircraft": "C172"}""";

    private static CourseReading Read(string folder) => CourseReader.Read(folder);

    /// <summary>A course of one lesson read on the ground, with whatever else the test puts in its folder.</summary>
    private string Tiny(Action<string>? more = null)
    {
        var folder = Folder("tiny", Manifest);
        File.WriteAllText(Path.Combine(folder, "course.json"), """{"stages": [{"number": 1, "title": "Only", "summary": "", "sections": [{"id": "s", "title": "S", "summary": "", "lessons": ["read"]}]}]}""");
        Directory.CreateDirectory(Path.Combine(folder, "lessons"));
        File.WriteAllText(Path.Combine(folder, "lessons", "read.json"), """{"id": "read", "kind": "ground", "title": "Read", "tagline": "", "briefing": "", "sections": [{"steps": ["Read at {vy} kts."]}], "targets": ["vy"], "diagram": "tape"}""");
        File.WriteAllText(Path.Combine(folder, "variables.json"), """[{"id": "vy", "value": 75, "label": "Vy", "unit": "kts"}]""");
        File.WriteAllText(Path.Combine(folder, "reference.json"), """
            {"title": "Reference", "blocks": [
              {"type": "speed-tape", "id": "tape", "tape": {"min": 30, "max": 175, "arcs": [{"label": "Normal", "from": 48, "to": 128, "tone": "green"}], "neverExceed": 163, "marks": [{"label": "Vy", "knots": "$vy"}]}},
              {"type": "figures", "figures": [{"id": "vy", "label": "Vy", "value": "{vy} kts"}]}]}
            """);
        more?.Invoke(folder);
        return folder;
    }

    [Fact]
    public void A_small_course_needs_little_and_its_variables_are_put_into_every_file()
    {
        var read = Read(Tiny());

        Assert.Null(read.Refused);
        var course = read.Course!;
        Assert.Equal("Read at 75 kts.", course.Curriculum.Lessons.Single().Sections![0].Steps[0]);
        Assert.Equal(75, course.Reference!.Blocks[0].Tape!.Marks[0].Knots);
        Assert.Equal("75 kts", course.Reference.Blocks[1].Figures![0].Value);
        Assert.Null(course.Checklists);
        Assert.Empty(course.Theory);
        Assert.Null(course.Manifest.LowFuelKg);
    }

    /// <summary>A course is taken as finished unless its manifest says otherwise, and one that says so is read like any other.</summary>
    [Fact]
    public void A_course_can_say_that_it_is_unfinished()
    {
        Assert.False(Read(Tiny()).Course!.Manifest.Unfinished);

        var read = Read(Tiny(folder => File.WriteAllText(Path.Combine(folder, "manifest.json"), Manifest.Replace("\"version\": 1,", "\"version\": 1, \"unfinished\": true,", StringComparison.Ordinal))));

        Assert.Null(read.Refused);
        Assert.True(read.Course!.Manifest.Unfinished);
        Assert.Equal(CourseFormat.Unfinished, CourseFormat.Needed(read.Course.Manifest));
    }

    [Theory]
    [InlineData("reference.json", """{"title": "R", "blocks": [{"type": "figures", "figures": [{"id": "other", "label": "O", "value": "1"}]}, {"type": "text", "id": "tape", "text": "t"}]}""", "points to the figure 'vy'")]
    [InlineData("reference.json", """{"title": "R", "blocks": [{"type": "figures", "figures": [{"id": "vy", "label": "Vy", "value": "{vy}"}]}]}""", "shows the block 'tape'")]
    [InlineData("reference.json", """{"title": "R", "blocks": [{"type": "marquee"}]}""", "no kind of block named 'marquee'")]
    [InlineData("reference.json", """{"title": "R", "blocks": [{"type": "image", "src": "../manifest.json", "alt": "a"}]}""", "must be a file in the course's images folder")]
    [InlineData("reference.json", """{"title": "R", "blocks": [{"type": "image", "src": "missing.png", "alt": "a"}]}""", "isn't in the course's images folder")]
    [InlineData("reference.json", """{"title": "R", "blocks": [{"type": "table", "columns": ["A", "B"], "rows": [["only one"]]}]}""", "one cell per column")]
    [InlineData("variables.json", """[{"id": "vx", "value": 65, "label": "Vx"}]""", "no variable named 'vy'")]
    [InlineData("theory.json", """[{"id": "lift", "title": "Lift", "tagline": "", "points": [], "figure": {"src": "gone.webp", "alt": "", "caption": ""}}]""", "picture 'gone.webp'")]
    public void A_course_whose_pages_dont_fit_is_refused_with_the_reason(string file, string content, string reason)
    {
        var read = Read(Tiny(folder => File.WriteAllText(Path.Combine(folder, file), content)));

        Assert.Contains(reason, read.Refused!.Problem, StringComparison.Ordinal);
    }

    /// <summary>The three-line course's flown lesson and its exercise, put into the tiny course, so it has something graded.</summary>
    private static void Flown(string folder)
    {
        var mock = Checkout.ThreeLinesFolder;
        Directory.CreateDirectory(Path.Combine(folder, "exercises"));
        File.Copy(Path.Combine(mock, "exercises", "mock-level-10.json"), Path.Combine(folder, "exercises", "mock-level-10.json"));
        File.Copy(Path.Combine(mock, "lessons", "mock-level-10.json"), Path.Combine(folder, "lessons", "mock-level-10.json"));
        File.Copy(Path.Combine(mock, "entries.json"), Path.Combine(folder, "entries.json"));
        File.WriteAllText(Path.Combine(folder, "course.json"), """{"stages": [{"number": 1, "title": "Only", "summary": "", "sections": [{"id": "s", "title": "S", "summary": "", "lessons": ["read", "mock-level-10"]}]}]}""");
    }

    /// <summary>A file with one piece of its text changed for another, written "old=>new". The old text must be there, or the case would test nothing.</summary>
    private static string Swapped(string text, string change)
    {
        var parts = change.Split("=>");
        Assert.Contains(parts[0], text, StringComparison.Ordinal);
        return text.Replace(parts[0], parts[1], StringComparison.Ordinal);
    }

    /// <summary>A way to be wrong that no file's content shows: a link, which could point anywhere on the student's disk.</summary>
    [Theory]
    [InlineData("images/secret.png", false)]
    [InlineData("voice/0123.mp3", false)]
    [InlineData("lessons/linked.json", false)]
    [InlineData("images", true)]
    public void A_course_with_a_link_in_it_is_refused(string link, bool toFolder)
    {
        var outside = Path.Combine(_root, toFolder ? "elsewhere" : "secret.txt");
        Directory.CreateDirectory(_root);
        if (toFolder) Directory.CreateDirectory(outside);
        else File.WriteAllText(outside, "not the course's");
        var folder = Tiny(course =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(course, link))!);
            if (toFolder) Directory.CreateSymbolicLink(Path.Combine(course, link), outside);
            else File.CreateSymbolicLink(Path.Combine(course, link), outside);
        });

        Assert.Contains($"'{link}' is a link", Read(folder).Refused!.Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void A_course_reached_through_a_link_is_read_and_our_own_courses_hold_none()
    {
        var real = Tiny();
        var through = Path.Combine(_root, "linked");
        Directory.CreateSymbolicLink(through, _root);

        Assert.Null(Read(Path.Combine(through, "tiny")).Refused);
        Assert.Equal(real, Path.Combine(_root, "tiny"));
        foreach (var course in Directory.GetDirectories(Checkout.CoursesDir)) Assert.Null(CourseLinks.First(course));
    }

    private const string Checklists = """
        {"title": "Checklists", "lede": "", "variants": [{"id": "g1000", "label": "G1000"}, {"id": "steam", "label": "Steam gauges"}], "checklists": [
          {"id": "quick", "title": "Quick", "summary": "", "groups": [{"id": "on-ground", "title": "On ground", "lists": [
            {"id": "start", "title": "Start", "items": [
              {"item": "Standby battery", "action": "ARM", "variants": {"steam": null}},
              {"item": "Avionics switches", "action": "OFF", "detail": "Both buses.", "variants": {"steam": {"item": "Avionics master"}}}]},
            {"id": "taxi", "title": "Taxi", "items": [{"item": "Brakes", "action": "TEST"}]}]}]}]}
        """;

    [Fact]
    public void Checklists_are_read_in_the_checklists_apps_format()
    {
        var read = Read(Tiny(folder => File.WriteAllText(Path.Combine(folder, "checklists.json"), Checklists)));

        Assert.Null(read.Refused);
        var checklists = read.Course!.Checklists!;
        Assert.Equal(["g1000", "steam"], checklists.Variants!.Select(v => v.Id));
        var start = checklists.Checklists.Single().Groups.Single().Lists[0];
        Assert.Null(start.Items[0].Variants!["steam"]);
        Assert.Equal(new ChecklistItemVariant(Item: "Avionics master"), start.Items[1].Variants!["steam"]);
        Assert.Equal("Both buses.", start.Items[1].Detail);
    }

    public static TheoryData<string, string, string> Strange => new()
    {
        { "lessons/again.json", """{"id": "read", "kind": "ground", "title": "Again", "tagline": "", "briefing": "", "sections": [{"steps": ["Again."]}]}""", "read" },
        { "exercises/again.json", "copy:exercises/mock-level-10.json", "mock-level-10" },
        { "exams/one.json", "exam", "belongs to no lesson" },
        { "exams/two.json", "exam-twice", "stage-01" },
        { "course.json", """{"stages": null}""", "course.json" },
        { "course.json", "[]", "course.json" },
        { "course.json", """{"stages": [{"number": 1, "title": "Only", "summary": "", "sections": [{"id": "s", "title": "S", "summary": "", "lessons": ["read", "mock-level-10", null]}]}]}""", "course.json" },
        { "variables.json", """[{"id": "vy", "value": "fast", "label": "Vy"}]""", "variables.json" },
        { "variables.json", """[null]""", "variables.json" },
        { "entries.json", "{}", "level" },
        { "entries.json", "null", "entries.json" },
        { "exercises/mock-level-10.json", """{"exerciseId": "mock-level-10", "syllabusVersion": 1, "aircraft": "C172", "tasks": null}""", "mock-level-10.json" },
        { "exercises/mock-level-10.json", """{"exerciseId": "mock-level-10", "syllabusVersion": 1, "aircraft": "C172", "tasks": [null]}""", "mock-level-10.json" },
        { "exercises/mock-level-10.json", """{"exerciseId": "mock-level-10", "syllabusVersion": 1, "aircraft": "C172", "tasks": []}""", "mock-level-10" },
        { "exercises/mock-level-10.json", "null", "mock-level-10.json" },
        { "lessons/read.json", "null", "read.json" },
        { "checklists.json", """{"title": "C", "lede": "", "checklists": [null]}""", "checklists.json" },
        { "checklists.json", """{"title": "C", "lede": "", "sets": []}""", "checklists.json" },
        { "checklists.json", "checklist:\"id\": \"quick\"=>\"id\": \"Quick one\"", "The checklist 'Quick one' needs an id of lower-case letters" },
        { "checklists.json", "checklist:\"id\": \"taxi\"=>\"id\": \"start\"", "the list 'start' is there twice" },
        { "checklists.json", "checklist:\"steam\": null=>\"floats\": null", "a line for the variant 'floats', which the course's checklists don't name" },
        { "reference.json", """{"title": "R", "blocks": [null]}""", "reference.json" },
        { "theory.json", "[null]", "theory.json" },
        { "lessons/read.json", """{"id": "Read/../Me", "kind": "ground", "title": "Read", "tagline": "", "briefing": "", "sections": [{"steps": ["Read."]}]}""", "lower-case" },
        { "course.json", """{"stages": [{"number": 1, "title": "Only", "summary": "", "sections": [{"id": "s", "title": "S", "summary": "", "lessons": ["read", "mock-level-10"]}]}], "links": [{"label": "Run", "url": "javascript:alert(1)"}]}""", "web address" },
        { "course.json", """{"stages": [{"number": 1, "title": "Only", "summary": "", "sections": [{"id": "s", "title": "S", "summary": "", "lessons": ["read", "mock-level-10"]}]}], "links": [{"label": "Run", "Url": "steam://run/1"}]}""", "web address" },
        { "manifest.json", """{"id": "tiny", "format": 18, "version": 1, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172", "somethingNew": true}""", "reads up to format 17" },
        { "manifest.json", """{"id": "tiny", "format": 1, "version": 1, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172", "unfinished": "yes"}""", "manifest.json" },
        { "manifest.json", """{"id": "tiny", "format": 1, "version": 1, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172", "unfinished": 1}""", "manifest.json" },
        { "manifest.json", """{"id": "tiny", "format": 1, "version": 1, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172", "unfinished": null}""", "manifest.json" },
        { "manifest.json", """{"id": "tiny", "version": 1, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172"}""", "format" },
        { "manifest.json", """{"id": "tiny", "format": 1, "version": 1, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172", "order": 0}""", "the order is a whole number from 1" },
        { "manifest.json", """{"id": "tiny", "format": 1, "version": 1, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172", "order": 10000}""", "the order is a whole number from 1" },
        { "manifest.json", """{"id": "tiny", "format": 1, "version": 1, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172", "order": 1.5}""", "manifest.json" },
        { "manifest.json", """{"id": "tiny", "format": 1, "version": 0, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172"}""", "from 1" },
        // Numbers that read well and grade badly: each of these crashed, slowed, or made a grade outside 0 to 100 before it was refused.
        { "manifest.json", """{"id": "tiny", "format": 1, "version": 1, "title": "Tiny", "summary": "", "author": "A", "aircraft": "C172", "lowFuelKg": 1e999}""", "the number 1e999 is too large" },
        { "exercises/mock-level-10.json", """swap:"limit": 100=>"limit": 1e999""", "mock-level-10.json: the number 1e999 is too large" },
        { "exercises/mock-level-10.json", """swap:"holdSeconds": 10=>"holdSeconds": -1""", "step 'hold' has a time of -1 seconds. A time is from 0 to 3600 seconds." },
        { "exercises/mock-level-10.json", """swap:"holdSeconds": 10=>"holdSeconds": 86400""", "step 'hold' has a time of 86400 seconds" },
        { "exercises/mock-level-10.json", """swap:"holdSeconds": 10=>"holdSeconds": 10, "minSeconds": -3""", "step 'hold' has a time of -3 seconds" },
        { "exercises/mock-level-10.json", """swap:"seconds": 5=>"seconds": 1e9""", "step 'hold' has a time of 1000000000 seconds" },
        { "exercises/mock-level-10.json", """swap:"checks": [=>"checks": [{"id": "long", "type": "duration", "label": "Long", "limit": -5, "scope": "hold"},""", "check 'long' has a limit of -5: it must be above zero" },
        { "exercises/mock-level-10.json", """swap:"checks": [=>"checks": [{"id": "rose", "type": "change", "label": "Rose", "field": "altitudeFtMsl", "target": 0},""", "check 'rose' has a target of 0: it must be above zero" },
        { "exercises/mock-level-10.json", """swap:"checks": [=>"checks": [{"id": "yaw", "type": "opposes", "label": "Yaw", "field": "slipDeg", "gateField": "rollRateDegS", "min": 0},""", "check 'yaw' asks for 0 movements" },
        { "exercises/mock-level-10.json", """swap:"checks": [=>"checks": [{"id": "quick", "type": "maxDuration", "label": "Quick", "limit": 0, "scope": "hold"},""", "check 'quick' needs an ideal from zero to below its limit" },
        { "exercises/mock-level-10.json", """swap:"checks": [=>"checks": [{"id": "tight", "type": "strayed", "label": "Tight", "limit": -5, "scope": "hold"},""", "check 'tight' needs an ideal from zero to below its limit" },
    };

    [Fact]
    public void The_exercise_the_odd_numbers_are_put_into_is_accepted_as_it_is()
    {
        var read = Read(Tiny(Flown));

        Assert.Null(read.Refused);
    }

    [Theory]
    [MemberData(nameof(Strange))]
    public void A_course_from_a_stranger_is_refused_whatever_is_wrong_with_it(string file, string content, string reason)
    {
        var read = Read(Tiny(folder =>
        {
            Flown(folder);
            var exam = Path.Combine(Checkout.CoursesDir, Checkout.OurCourse, "exams", "stage-01.json");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, file))!);
            if (content == "exam-twice") File.Copy(exam, Path.Combine(folder, "exams", "one.json"));
            if (content is "exam" or "exam-twice") File.Copy(exam, Path.Combine(folder, file));
            else if (content.StartsWith("copy:", StringComparison.Ordinal)) File.Copy(Path.Combine(folder, content[5..]), Path.Combine(folder, file));
            else if (content.StartsWith("checklist:", StringComparison.Ordinal)) File.WriteAllText(Path.Combine(folder, file), Swapped(Checklists, content[10..]));
            else if (content.StartsWith("swap:", StringComparison.Ordinal)) File.WriteAllText(Path.Combine(folder, file), Swapped(File.ReadAllText(Path.Combine(folder, file)), content[5..]));
            else File.WriteAllText(Path.Combine(folder, file), content);
        }));

        Assert.Null(read.Course);
        Assert.Equal("tiny", read.Refused!.Folder);
        Assert.Contains(reason, read.Refused.Problem, StringComparison.Ordinal);
    }
}
