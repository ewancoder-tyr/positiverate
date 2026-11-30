using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>The engine's description is what a tool for building courses makes its forms from, so it must name everything a course's files can hold.</summary>
public sealed class EngineDescriptionTests
{
    private static readonly string[] Plain = ["number", "text", "flag", "field", "check", "condition", "pattern"];

    private static async Task<EngineInfo> EngineAsync()
    {
        await using var school = await TestSchool.StartAsync();
        return (await school.Http.GetFromJsonAsync<EngineInfo>("/api/engine", JsonSerializerOptions.Web))!;
    }

    [Fact]
    public async Task Every_property_written_in_our_courses_files_is_described()
    {
        var engine = await EngineAsync();
        var undescribed = new SortedSet<string>(StringComparer.Ordinal);
        var files = 0;

        foreach (var course in TestSchool.OurCourses.Values.Select(course => course.Folder))
        {
            foreach (var file in Directory.GetFiles(course, "*.json", SearchOption.AllDirectories))
            {
                var path = Path.GetRelativePath(course, file).Replace('\\', '/');
                // What a voice's folder holds beside its audio is the voice's, not a file the course is written in.
                if (path.StartsWith(LineAudio.Folder + "/", StringComparison.Ordinal)) continue;

                var kind = CourseLayout.Find(path)!;
                var described = engine.Files.Single(f => f.Name == kind.Path);
                using var json = JsonDocument.Parse(File.ReadAllBytes(file));
                Walk(engine, described.Type, described.Of, json.RootElement, kind.Path, undescribed);
                files++;
            }
        }

        Assert.True(files > 100, "Our courses were not found.");
        Assert.Empty(undescribed);
    }

    [Fact]
    public async Task What_the_later_course_formats_added_is_described()
    {
        var engine = await EngineAsync();
        var names = (string shape) => engine.Shapes.Single(s => s.Name == shape).Parameters.Select(p => p.Name).ToList();

        Assert.Equal(CourseFormat.Current, engine.CourseFormat);
        Assert.Superset(new HashSet<string> { "order", "unfinished", "clonedFrom" }, names("CourseManifest").ToHashSet());
        Assert.Superset(new HashSet<string> { "setUp", "weather", "caution" }, names("PartSpec").ToHashSet());
        Assert.Contains("windFromRunwayDeg", names("WeatherSpec"));
        Assert.Contains("aimPointM", names("SetUpSpec"));
        Assert.Superset(new HashSet<string> { "runwayHeadingOffDeg", "runwayDriftKt", "crosswindKt" }, engine.Fields.Select(f => f.Name).ToHashSet());
    }

    [Fact]
    public async Task A_file_a_list_a_map_and_a_fixed_choice_are_described_as_what_they_are()
    {
        var engine = await EngineAsync();
        var file = (string path) => engine.Files.Single(f => f.Name == path);
        var parameter = (string shape, string name) => engine.Shapes.Single(s => s.Name == shape).Parameters.Single(p => p.Name == name);

        Assert.Equal(new KindParameter("manifest.json", "object", true, "CourseManifest"), file("manifest.json"));
        Assert.Equal(new KindParameter("entries.json", "map", false, "TaskSpec"), file("entries.json"));
        Assert.Equal(new KindParameter("theory.json", "list", false, "TheoryTopic"), file("theory.json"));

        var tasks = parameter("ExerciseSpec", "tasks");
        Assert.Equal(("list", "TaskSpec", true), (tasks.Type, tasks.Of, tasks.Required));
        Assert.Equal(("pattern", true), (parameter("TaskSpec", "pattern").Type, parameter("TaskSpec", "pattern").Required));
        Assert.Equal(("list", "check"), (parameter("TaskSpec", "checks").Type, parameter("TaskSpec", "checks").Of));
        Assert.Equal(("list", "condition"), (parameter("StepSpec", "conditions").Type, parameter("StepSpec", "conditions").Of));
        Assert.Equal(("object", "SetUpSpec", false), (parameter("PartSpec", "setUp").Type, parameter("PartSpec", "setUp").Of, parameter("PartSpec", "setUp").Required));

        Assert.Equal(engine.LessonKinds, parameter("Lesson", "kind").Choices);
        Assert.Equal(("list", "text"), (parameter("FailureSpec", "systems").Type, parameter("FailureSpec", "systems").Of));
        Assert.Equal(engine.Systems, parameter("FailureSpec", "systems").Choices);

        // A pattern's steps are reached through the kind, and a step's shape is listed once all the same.
        Assert.Equal("StepSpec", engine.Patterns.Single(p => p.Name == "sequence").Parameters.Single(p => p.Name == "steps").Of);
        Assert.Single(engine.Shapes, s => s.Name == "StepSpec");
    }

    [Fact]
    public async Task Every_line_of_help_is_for_a_property_that_is_described_and_is_given_with_it()
    {
        var engine = await EngineAsync();
        var given = engine.Shapes.SelectMany(s => s.Parameters.Where(p => p.Help is not null).Select(p => $"{s.Name}.{p.Name}")).ToHashSet();

        Assert.NotEmpty(ShapeDescriber.Help);
        Assert.All(ShapeDescriber.Help, line => Assert.False(string.IsNullOrWhiteSpace(line.Value)));
        Assert.Empty(ShapeDescriber.Help.Keys.Except(given));
        Assert.StartsWith("Where the 3° path", engine.Shapes.Single(s => s.Name == "SetUpSpec").Parameters.Single(p => p.Name == "aimPointM").Help, StringComparison.Ordinal);
    }

    [Fact]
    public async Task What_the_code_does_not_say_of_a_text_is_said_from_the_hints()
    {
        var engine = await EngineAsync();
        var parameter = (string shape, string name) => engine.Shapes.Single(s => s.Name == shape).Parameters.Single(p => p.Name == name);
        var all = engine.Shapes.Select(s => s.Parameters).Concat(engine.Checks.Concat(engine.Conditions).Concat(engine.Patterns).Select(k => k.Parameters)).SelectMany(p => p).ToList();

        Assert.Equal(["final", "base", "runway", "parked"], parameter("SetUpSpec", "place").Choices);
        Assert.Equal("entry", parameter("PartSpec", "entry").Refers);
        Assert.Equal(("list", "text", "lesson"), (parameter("CourseSection", "lessons").Type, parameter("CourseSection", "lessons").Of, parameter("CourseSection", "lessons").Refers));
        // What is declared once on the base of every check is said on each kind of check.
        Assert.All(engine.Checks, check => Assert.Equal(engine.StrictnessCategories, check.Parameters.Single(p => p.Name == "category").Choices));
        Assert.Equal("step", engine.Checks.Single(c => c.Name == "deviation").Parameters.Single(p => p.Name == "fromStep").Refers);
        Assert.Equal(engine.BlockTypes, parameter("PageBlock", "type").Choices);

        // Every hint lands on a property that is described.
        foreach (var (key, hint) in ShapeDescriber.Hints)
        {
            var name = key[(key.IndexOf('.', StringComparison.Ordinal) + 1)..];
            Assert.Contains(all, p => p.Name == name && (hint.Refers is null ? p.Choices is not null && p.Choices.SequenceEqual(hint.Choices!) : p.Refers == hint.Refers));
        }
    }

    private static void Walk(EngineInfo engine, string type, string? of, JsonElement value, string where, ISet<string> undescribed)
    {
        if (value.ValueKind == JsonValueKind.Null) return;

        switch (type)
        {
            case "object":
                Properties(engine, engine.Shapes.Single(s => s.Name == of).Parameters, value, $"{where} ({of})", undescribed, null);
                break;
            case "check":
                Kind(engine, engine.Checks, "type", value, where, undescribed);
                break;
            case "condition":
                Kind(engine, engine.Conditions, "op", value, where, undescribed);
                break;
            case "pattern":
                Kind(engine, engine.Patterns, "kind", value, where, undescribed);
                break;
            case "list":
                foreach (var item in value.EnumerateArray()) Walk(engine, Inside(of!).Type, Inside(of!).Of, item, where, undescribed);
                break;
            case "map":
                foreach (var entry in value.EnumerateObject()) Walk(engine, Inside(of!).Type, Inside(of!).Of, entry.Value, where, undescribed);
                break;
            default:
                Assert.Contains(type, Plain);
                break;
        }
    }

    private static void Kind(EngineInfo engine, IReadOnlyList<KindInfo> family, string named, JsonElement value, string where, ISet<string> undescribed)
    {
        var name = value.GetProperty(named).GetString();
        Properties(engine, family.Single(k => k.Name == name).Parameters, value, $"{where} ({named} {name})", undescribed, named);
    }

    private static void Properties(EngineInfo engine, IReadOnlyList<KindParameter> parameters, JsonElement value, string where, ISet<string> undescribed, string? named)
    {
        foreach (var property in value.EnumerateObject().Where(p => p.Name != named))
        {
            if (parameters.SingleOrDefault(p => p.Name == property.Name) is { } parameter) Walk(engine, parameter.Type, parameter.Of, property.Value, where, undescribed);
            else undescribed.Add($"{where}: {property.Name}");
        }
    }

    /// <summary>What a list or a map holds, read back from the one word it is described by.</summary>
    private static (string Type, string? Of) Inside(string of) =>
        of.StartsWith("list of ", StringComparison.Ordinal) ? ("list", of["list of ".Length..])
        : of.StartsWith("map of ", StringComparison.Ordinal) ? ("map", of["map of ".Length..])
        : Plain.Contains(of) ? (of, null)
        : ("object", of);
}
