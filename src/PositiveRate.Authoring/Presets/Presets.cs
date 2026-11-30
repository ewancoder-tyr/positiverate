using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace PositiveRate.Authoring;

/// <param name="Type">
/// "text", "number" (a number, or a variable of the course by its name, <c>$vy</c>), "field" (a telemetry field), "id" (the new
/// step's id), "category" (a strictness category, or empty for none), "unit" (as written after a value; it follows the field chosen),
/// "previous" (the id of the step before the new one in its task, which the page knows and the author is not asked for: a preset
/// that has it measures from that step, and cannot be the first step of a task).
/// </param>
/// <param name="Start">What the input starts as, as text.</param>
/// <param name="Capture">The input is the reading's own value, so a host with a sim can fill it with what the aircraft reads now.</param>
public sealed record PresetInput(string Name, string Label, string Type, string Start, string? Help = null, bool Capture = false);

public sealed record PresetInfo(string Id, string Group, string Title, string Summary, IReadOnlyList<PresetInput> Inputs);

/// <param name="Inputs">Each input's value as text, by its name.</param>
public sealed record ApplyPresetRequest(IReadOnlyDictionary<string, string> Inputs);

/// <summary>One step of a task and the checks that grade it, as an exercise's file writes them.</summary>
public sealed record AppliedPreset(JsonObject Step, JsonArray Checks);

/// <summary>
/// Recipes that write a step's target and the check that grades it together, so what is graded is always what is shown.
/// They are data, in <c>Presets/presets.json</c>: a step and its checks as an exercise writes them, with <c>"{name}"</c> where an
/// input goes. A new preset is a new entry there; <c>PresetsTests</c> reads what each one makes with the school's own reader.
/// A preset only writes what the forms can also write: it is a shorter way, never another format.
/// </summary>
public sealed class Presets
{
    private sealed record Recipe(string Id, string Group, string Title, string Summary, IReadOnlyList<PresetInput> Inputs, JsonObject Step, JsonArray Checks);

    private static readonly IReadOnlyList<Recipe> Recipes = Read();

    public IReadOnlyList<PresetInfo> All { get; } = [.. Recipes.Select(r => new PresetInfo(r.Id, r.Group, r.Title, r.Summary, r.Inputs))];

    /// <exception cref="AuthoringException">There is no such preset, or an input is missing or is not what it must be.</exception>
    public AppliedPreset Apply(string presetId, IReadOnlyDictionary<string, string> inputs)
    {
        var recipe = Recipes.FirstOrDefault(r => r.Id == presetId) ?? throw new AuthoringException(404, "There is no such preset.");
        var values = recipe.Inputs.ToDictionary(input => input.Name, input => (JsonNode?)Value(input, Typed(input, inputs.GetValueOrDefault(input.Name) ?? "")));
        return new AppliedPreset((JsonObject)Filled(recipe.Step, values)!, (JsonArray)Filled(recipe.Checks, values)!);
    }

    /// <summary>Trimmed, except a unit: it is written after a value as it is, " kts" with a space and "°" without.</summary>
    private static string Typed(PresetInput input, string text) => input.Type == "unit" ? text : text.Trim();

    /// <summary>Null where an input may be left empty.</summary>
    private static JsonValue? Value(PresetInput input, string text) => input.Type switch
    {
        "number" when text.StartsWith('$') && text.Length > 1 => JsonValue.Create(text),
        "number" => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && double.IsFinite(number)
            ? JsonValue.Create(number)
            : throw AuthoringException.Invalid($"{input.Label}: a number, or a variable of the course by its name, such as $vy."),
        "previous" => CourseIds.IsPlain(text) ? JsonValue.Create(text) : throw AuthoringException.Invalid("This preset measures from the step before it, and the task has no step yet. Add another step first."),
        "id" => CourseIds.IsPlain(text) ? JsonValue.Create(text) : throw AuthoringException.Invalid($"{input.Label} {CourseIds.Rule}."),
        "category" or "unit" => text.Length == 0 ? null : JsonValue.Create(text),
        _ => text.Length > 0 ? JsonValue.Create(text) : throw AuthoringException.Invalid($"{input.Label} is empty."),
    };

    /// <summary>A copy of a recipe's JSON with each <c>"{name}"</c> replaced by that input's value. A property whose input was left empty is left out.</summary>
    private static JsonNode? Filled(JsonNode? node, Dictionary<string, JsonNode?> values)
    {
        switch (node)
        {
            case JsonObject json:
                var filled = new JsonObject();
                foreach (var (name, value) in json)
                {
                    if (Placeholder(value) is { } input && values[input] is null) continue;
                    filled[name] = Filled(value, values);
                }
                return filled;
            case JsonArray list:
                return new JsonArray([.. list.Select(item => Filled(item, values))]);
            default:
                if (Placeholder(node) is { } named) return values[named]!.DeepClone();
                // Inside a longer text an input is put in as text: "{id}-check" names the check after its step.
                return node is JsonValue text && text.TryGetValue<string>(out var written)
                    ? JsonValue.Create(values.Aggregate(written, (filled, input) => filled.Replace($"{{{input.Key}}}", input.Value?.ToString() ?? "", StringComparison.Ordinal)))
                    : node?.DeepClone();
        }
    }

    /// <summary>The input a value stands for, when it is a text that is exactly <c>{name}</c>.</summary>
    private static string? Placeholder(JsonNode? node) =>
        node is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 2 && text[0] == '{' && text[^1] == '}' ? text[1..^1] : null;

    private static List<Recipe> Read()
    {
        using var stream = typeof(Presets).Assembly.GetManifestResourceStream("presets.json")!;
        return JsonSerializer.Deserialize<List<Recipe>>(stream, JsonSerializerOptions.Web)!;
    }
}
