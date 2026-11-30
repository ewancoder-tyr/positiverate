using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>
/// One thing that can be written on a kind of check, condition, or pattern, or on any other object of a course's files, by its name in JSON.
/// </summary>
/// <param name="Type">
/// "number", "text", "flag", "field" (a telemetry field's name), "check", "condition", "pattern" (one of the engine's kinds, named by its
/// "type", "op", or "kind"), "object" (the shape named in Of), "list" or "map" (of what Of says; a map's keys are texts).
/// </param>
/// <param name="Of">For an object, the shape's name. For a list or a map, the type of each value, or the shape's name where the values are objects.</param>
/// <param name="Choices">The values a text can have, where they are a fixed list. On a list or a map of such texts, the values each can have.</param>
/// <param name="Help">What the property means, in a sentence for whoever fills it in. Left out where nothing is written for it yet (<c>Engine/help.json</c>).</param>
/// <param name="Refers">
/// What a text names, where it names something else of the course: "lesson", "exam", "entry" (a shared opening task of entries.json),
/// "task" or "step" (an id within the same exercise). A tool offers the ones there are. On a list, what each text in it names.
/// </param>
public sealed record KindParameter(string Name, string Type, bool Required, string? Of = null, IReadOnlyList<string>? Choices = null, string? Help = null, string? Refers = null);

/// <summary>What the code does not say of a text property and a tool needs: the values it can have, or what it names (<c>Engine/hints.json</c>).</summary>
public sealed record PropertyHint(IReadOnlyList<string>? Choices = null, string? Refers = null);

/// <summary>An object a course's files can hold, other than the engine's kinds: a part, a step, a set-up, a lesson, a block of a page.</summary>
public sealed record ShapeInfo(string Name, IReadOnlyList<KindParameter> Parameters);

/// <summary>
/// Describes the types a course's files are read as, from the types themselves: what can be written on each, and every shape reached from them.
/// It reads the same properties the JSON reader does, so a property added to a course's format is described without a word here.
/// </summary>
public sealed class ShapeDescriber
{
    // Not safe to share between threads, so each describer has its own.
    private readonly NullabilityInfoContext _nullability = new();

    /// <summary>
    /// What is written to help with a property, by the name of the type that declares it and the property's as JSON writes it: "SetUpSpec.aimPointM".
    /// It is words, so it is a file of words and not code; <c>EngineDescriptionTests</c> fails on a line for a property that is not there.
    /// </summary>
    public static IReadOnlyDictionary<string, string> Help { get; } = Read<string>("help.json");

    /// <summary>
    /// The fixed values of a text that is not an enum in the code, and what a text names, by the same key as <see cref="Help"/>.
    /// The code that reads a course checks these values in its own places; this file says them to a tool, and
    /// <c>EngineDescriptionTests</c> fails on a line for a property that is not there.
    /// </summary>
    public static IReadOnlyDictionary<string, PropertyHint> Hints { get; } = Read<PropertyHint>("hints.json");

    private readonly Dictionary<string, ShapeInfo?> _shapes = new(StringComparer.Ordinal);

    /// <summary>Every shape reached so far from what was described, by name.</summary>
    public IReadOnlyList<ShapeInfo> Shapes => [.. _shapes.Values.OfType<ShapeInfo>().OrderBy(s => s.Name, StringComparer.Ordinal)];

    /// <summary>
    /// What can be written on a type: what must be written first, and within that in the order the type declares it, which is the order
    /// its author thought of it in (an id, a kind, a title) and the order a form shows it in. The shapes its properties hold are described along with it.
    /// </summary>
    public IReadOnlyList<KindParameter> Parameters(Type type) =>
        [.. type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.SetMethod is { IsPublic: true } && p.GetCustomAttribute<JsonIgnoreAttribute>() is not { Condition: JsonIgnoreCondition.Always })
            .OrderBy(p => p.MetadataToken)
            .Select(p => (Property: p, Name: JsonNamingPolicy.CamelCase.ConvertName(p.Name)))
            .Select(p => (p.Property, p.Name, Key: $"{p.Property.DeclaringType!.Name}.{p.Name}", Value: Value(p.Property.PropertyType)))
            .Select(p => p.Value with
            {
                Name = p.Name,
                Required = IsRequired(type, p.Property),
                Help = Help.GetValueOrDefault(p.Key),
                Choices = Hints.GetValueOrDefault(p.Key)?.Choices ?? p.Value.Choices,
                Refers = Hints.GetValueOrDefault(p.Key)?.Refers,
            })
            .OrderBy(p => !p.Required)];

    /// <summary>What a value of a type is in a course's file. An object's shape is described along with it.</summary>
    public KindParameter Value(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(TelemetryField)) return Plain("field");
        if (type == typeof(string)) return Plain("text");
        if (type == typeof(bool)) return Plain("flag");
        if (type == typeof(double) || type == typeof(int) || type == typeof(long)) return Plain("number");
        if (type.IsEnum) return Plain("text") with { Choices = [.. Enum.GetValues(type).Cast<object>().Select(value => JsonSerializer.Serialize(value, type).Trim('"'))] };
        if (type == typeof(CheckSpec)) return Plain("check");
        if (type == typeof(ConditionSpec)) return Plain("condition");
        if (type == typeof(TaskPattern)) return Plain("pattern");
        if (ValuesOf(type) is var (collection, values))
        {
            var inside = Value(values);
            return Plain(collection) with { Of = Inside(inside), Choices = inside.Choices };
        }

        Describe(type);
        return Plain("object") with { Of = type.Name };
    }

    private static KindParameter Plain(string type) => new("", type, Required: false);

    /// <summary>What a list or a map holds, in one word where that is enough: "text", a shape's name, or "list of text" for one inside another.</summary>
    private static string Inside(KindParameter value) => value.Type switch
    {
        "object" => value.Of!,
        "list" or "map" => $"{value.Type} of {value.Of}",
        _ => value.Type,
    };

    private void Describe(Type type)
    {
        // Named before its properties are read: a shape may hold itself.
        if (!_shapes.TryAdd(type.Name, null)) return;

        _shapes[type.Name] = new ShapeInfo(type.Name, Parameters(type));
    }

    private static (string Collection, Type Values)? ValuesOf(Type type)
    {
        if (!typeof(IEnumerable).IsAssignableFrom(type)) return null;

        var arguments = type.GetGenericArguments();
        return arguments.Length == 2 ? ("map", arguments[1]) : ("list", arguments.Length == 1 ? arguments[0] : type.GetElementType() ?? typeof(object));
    }

    private bool IsRequired(Type type, PropertyInfo property) => property.GetCustomAttribute<RequiredMemberAttribute>() is not null || IsRequiredByConstructor(type, property);

    /// <summary>A record's positional parameter without a default must be written.</summary>
    private bool IsRequiredByConstructor(Type type, PropertyInfo property) =>
        type.GetConstructors().OrderByDescending(c => c.GetParameters().Length).FirstOrDefault()?.GetParameters()
            .FirstOrDefault(p => string.Equals(p.Name, property.Name, StringComparison.OrdinalIgnoreCase)) is { HasDefaultValue: false } parameter
        && _nullability.Create(parameter).WriteState != NullabilityState.Nullable;

    private static Dictionary<string, T> Read<T>(string resource)
    {
        using var stream = typeof(ShapeDescriber).Assembly.GetManifestResourceStream(resource)!;
        return JsonSerializer.Deserialize<Dictionary<string, T>>(stream, JsonSerializerOptions.Web)!;
    }
}
