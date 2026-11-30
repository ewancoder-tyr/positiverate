using System.Text.Json;
using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>How a telemetry field reads to a pilot. Kind is "ratio" for a value shown as percent, "flag" for on or off, and left out for a plain number.</summary>
public sealed record FieldInfo(string Name, string Label, string Unit, int Digits = 0, string? Kind = null);

/// <summary>One kind of check, condition, or task pattern, as an exercise names it, with what it does and what can be set on it.</summary>
public sealed record KindInfo(string Name, string Summary, IReadOnlyList<KindParameter> Parameters);

/// <summary>
/// Everything a course can be made of, as data: what a tool for building courses would offer. It describes the engine and changes nothing in it.
/// The initial states are not here: they are each course's own (its entries.json). Nor are the limits on placing the aircraft and on the weather,
/// which only the connector knows, since it alone decides what may touch the sim.
/// </summary>
/// <param name="Fields">Every telemetry field an exercise can read, with how it is shown. One without a label of its own is shown by its name.</param>
/// <param name="Systems">The systems of the aircraft an exercise can fail.</param>
/// <param name="StrictnessCategories">What a check can be counted under, so a student's strictness profile scales its limit.</param>
/// <param name="LevelFactors">What every limit is multiplied by at each level of the mastery ladder, from level 1.</param>
/// <param name="Files">The JSON files a course is made of, each with what it holds, described as a <see cref="KindParameter"/> whose name is the file's path.</param>
/// <param name="Shapes">Every object those files can hold apart from the kinds of check, condition, and pattern: a part, a step, a set-up, the weather, a lesson, a block.</param>
/// <param name="CourseFormat">The latest course format this school reads (<see cref="PositiveRate.Server.CourseFormat"/>): a course written in a later one is refused.</param>
public sealed record EngineInfo(
    int CourseFormat, string GraderVersion, IReadOnlyList<FieldInfo> Fields, IReadOnlyList<KindInfo> Checks, IReadOnlyList<KindInfo> Conditions, IReadOnlyList<KindInfo> Patterns,
    IReadOnlyList<string> Systems, IReadOnlyList<string> StrictnessCategories, IReadOnlyList<double> LevelFactors, IReadOnlyList<string> LessonKinds, IReadOnlyList<string> BlockTypes,
    IReadOnlyList<KindParameter> Files, IReadOnlyList<ShapeInfo> Shapes);

/// <summary>Describes the engine from the engine itself, so the description can't drift from what a course is really read with.</summary>
public sealed class EngineDescription(ProfileService profiles)
{
    /// <summary>The kinds of block a course's page can be made of, as <see cref="PageBlock"/> reads them.</summary>
    private static readonly string[] BlockTypes = ["text", "table", "image", "annotated-image", "speed-tape", "figures"];

    private static readonly IReadOnlyDictionary<string, FieldInfo> Labelled = ReadLabels();

    private readonly Lazy<EngineInfo> _info = new(() => Describe(profiles));

    public EngineInfo Info => _info.Value;

    private static EngineInfo Describe(ProfileService profiles)
    {
        // One describer for everything, so a shape that a kind and a file both hold is listed once.
        var shapes = new ShapeDescriber();
        var kinds = (IReadOnlyList<SpecTypeInfo> family) => family.Select(kind => new KindInfo(kind.Name, kind.Summary, shapes.Parameters(kind.Type))).ToList();
        var (checks, conditions, patterns) = (kinds(SpecTypes.Checks), kinds(SpecTypes.Conditions), kinds(SpecTypes.Patterns));
        var files = CourseLayout.Files.Select(file => shapes.Value(file.Type) with { Name = file.Path, Required = file.Required }).ToList();

        return new EngineInfo(
            CourseFormat.Current, ExerciseGrader.Version,
            [.. TelemetryField.All.Select(f => Labelled.GetValueOrDefault(f.Name) ?? new FieldInfo(f.Name, f.Name, "")).OrderBy(f => f.Name, StringComparer.Ordinal)],
            checks, conditions, patterns,
            [.. Enum.GetValues<SimSystem>().Select(s => JsonSerializer.Serialize(s, ProtocolInfo.Json).Trim('"'))],
            [.. profiles.Categories()],
            [.. Enumerable.Range(1, Strictness.TopLevel).Select(Strictness.LevelFactor)],
            [.. Enum.GetValues<LessonKind>().Select(k => JsonSerializer.Serialize(k).Trim('"'))],
            BlockTypes, files, shapes.Shapes);
    }

    private static Dictionary<string, FieldInfo> ReadLabels()
    {
        using var stream = typeof(EngineDescription).Assembly.GetManifestResourceStream("fields.json")!;
        var fields = JsonSerializer.Deserialize<List<FieldInfo>>(stream, JsonSerializerOptions.Web)!;
        if (fields.FirstOrDefault(f => TelemetryField.Find(f.Name) is null) is { } unknown) throw new InvalidOperationException($"fields.json labels '{unknown.Name}', which is not a telemetry field.");

        return fields.ToDictionary(f => f.Name);
    }
}
