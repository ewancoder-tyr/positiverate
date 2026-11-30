using System.Text.Json;
using System.Text.Json.Nodes;

namespace PositiveRate.Authoring;

/// <param name="Kind">The lesson's kind as its file says it: maneuver, ground, study, and so on.</param>
/// <param name="Flown">The course has an exercise of the same id: the lesson is flown and graded.</param>
public sealed record LessonSummary(string Id, string Title, string Kind, bool Flown);

/// <param name="Id">Also names the lesson's file.</param>
/// <param name="Kind">What it starts as: one of <see cref="DraftLessons.Kinds"/>.</param>
/// <param name="Section">The id of the section of the course it is put at the end of.</param>
public sealed record AddLessonRequest(string Id, string Title, string Kind, string Section);

/// <summary>
/// The lessons of a course being worked on, as its outline needs them. A new lesson starts from what its kind needs (with its
/// exercise, for one that is flown). It writes through <see cref="DraftFiles"/>, so each file it touches is a change that can be undone.
/// </summary>
public sealed class DraftLessons(DraftFolders folders, DraftFiles files)
{
    private const string Prefix = "Starters/";
    private const string CourseFile = "course.json";
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>What a new lesson can start as: flown and graded, read and ticked, sent to outside material, questions, or the end of a stage.</summary>
    public static readonly IReadOnlyList<string> Kinds = ["flown", "ground", "study", "drill", "milestone"];

    /// <summary>Sorted by id. A lesson whose file cannot be read is named by its id alone.</summary>
    public IReadOnlyList<LessonSummary> All(string id)
    {
        var folder = folders.Existing(id);
        var lessons = Path.Combine(folder, "lessons");
        if (!Directory.Exists(lessons)) return [];

        return [.. Directory.GetFiles(lessons, "*.json")
            .Select(file => (File: file, Id: Path.GetFileNameWithoutExtension(file)))
            .Where(lesson => CourseIds.IsPlain(lesson.Id))
            .OrderBy(lesson => lesson.Id, StringComparer.Ordinal)
            .Select(lesson =>
            {
                var json = Parsed(lesson.File);
                return new LessonSummary(lesson.Id, Text(json, "title") ?? lesson.Id, Text(json, "kind") ?? "", File.Exists(Path.Combine(folder, "exercises", lesson.Id + ".json")));
            })];
    }

    /// <summary>Starts a lesson and puts it at the end of a section.</summary>
    /// <exception cref="AuthoringException">The id is taken or is not an id, the kind is not one there is, or the course has no such section.</exception>
    public void Add(string id, AddLessonRequest request)
    {
        var folder = folders.Existing(id);
        if (!Kinds.Contains(request.Kind)) throw AuthoringException.Invalid($"A new lesson is one of: {string.Join(", ", Kinds)}.");
        if (!CourseIds.IsPlain(request.Id)) throw AuthoringException.Invalid($"A lesson's id {CourseIds.Rule}.");
        var title = request.Title.Trim();
        if (title.Length is 0 or > DraftCreator.LongestTitle) throw AuthoringException.Invalid($"A lesson needs a title of at most {DraftCreator.LongestTitle} characters.");
        if (File.Exists(Path.Combine(folder, "lessons", request.Id + ".json")) || File.Exists(Path.Combine(folder, "exercises", request.Id + ".json")))
            throw AuthoringException.Conflict($"The course already has a lesson or an exercise called '{request.Id}'.");

        var course = Parsed(Path.Combine(folder, CourseFile)) ?? throw AuthoringException.Invalid("The course's course.json cannot be read. Mend it first.");
        var section = Sections(course).FirstOrDefault(s => Text(s, "id") == request.Section) ?? throw AuthoringException.Invalid($"The course has no section '{request.Section}'.");
        if (section["lessons"] is not JsonArray placed) section["lessons"] = placed = [];
        placed.Add(request.Id);

        var lesson = Starter(request.Kind + ".json");
        lesson["id"] = request.Id;
        lesson["title"] = title;
        files.Write(id, $"lessons/{request.Id}.json", lesson.ToJsonString(Indented));
        if (request.Kind == "flown")
        {
            var exercise = Starter("flown.exercise.json");
            exercise["exerciseId"] = request.Id;
            if (Text(Parsed(Path.Combine(folder, CoursePackage.ManifestFile)), "aircraft") is { Length: > 0 } aircraft) exercise["aircraft"] = aircraft;
            files.Write(id, $"exercises/{request.Id}.json", exercise.ToJsonString(Indented));
        }
        files.Write(id, CourseFile, course.ToJsonString(Indented));
    }

    /// <summary>Takes a lesson out of every section that names it, and deletes its file and its exercises, the other ways to fly it included.</summary>
    /// <exception cref="AuthoringException">The course has no such lesson.</exception>
    public void Remove(string id, string lesson)
    {
        var folder = folders.Existing(id);
        if (!CourseIds.IsPlain(lesson) || !File.Exists(Path.Combine(folder, "lessons", lesson + ".json"))) throw AuthoringException.NotFound();

        if (Parsed(Path.Combine(folder, CourseFile)) is { } course)
        {
            var named = Sections(course).Select(s => s["lessons"]).OfType<JsonArray>()
                .SelectMany(list => list.Where(l => l is JsonValue value && value.TryGetValue<string>(out var text) && text == lesson).ToList().Select(l => (list, l))).ToList();
            foreach (var (list, entry) in named) list.Remove(entry);
            if (named.Count > 0) files.Write(id, CourseFile, course.ToJsonString(Indented));
        }
        files.Delete(id, $"lessons/{lesson}.json");
        if (File.Exists(Path.Combine(folder, "exercises", lesson + ".json"))) files.Delete(id, $"exercises/{lesson}.json");
        foreach (var other in OtherWays(folder, lesson)) files.Delete(id, $"exercises/{other}.json");
    }

    /// <summary>The ids of the exercises that name the lesson as the one they are another way to fly.</summary>
    private static List<string> OtherWays(string folder, string lesson) =>
        Directory.Exists(Path.Combine(folder, "exercises"))
            ? Directory.GetFiles(Path.Combine(folder, "exercises"), "*.json")
                .Select(path => (Id: Path.GetFileNameWithoutExtension(path), Json: Parsed(path)))
                .Where(e => CourseIds.IsPlain(e.Id) && e.Json is not null && Text(e.Json, "alternativeOf") == lesson)
                .Select(e => e.Id).ToList()
            : [];

    private static IEnumerable<JsonObject> Sections(JsonObject course) =>
        (course["stages"] as JsonArray ?? []).OfType<JsonObject>().SelectMany(stage => (stage["sections"] as JsonArray ?? []).OfType<JsonObject>());

    private static JsonObject Starter(string name)
    {
        using var from = typeof(DraftLessons).Assembly.GetManifestResourceStream(Prefix + name)!;
        return (JsonObject)JsonNode.Parse(from)!;
    }

    private static JsonObject? Parsed(string file)
    {
        try
        {
            return File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file)) as JsonObject : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonObject? json, string name) => json?[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
