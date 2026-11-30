using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace PositiveRate.Grader;

/// <summary>
/// A figure a course declares once and uses in many places: a V-speed, a pattern altitude, a bank.
/// No arithmetic: a figure worked out from another is its own variable, named by what it means.
/// </summary>
/// <param name="Id">Lower-case letters, digits, and hyphens. What exercises and texts name it by.</param>
/// <param name="Label">What it is called on a page, such as "Vy".</param>
/// <param name="Unit">As written after the value, such as "kts".</param>
/// <param name="Source">Where the figure comes from, such as a section of the POH.</param>
/// <param name="Note">What it means, for the page that lists the variables.</param>
/// <param name="Spoken">The name a recorded voice says in place of the number, such as "V Y". Read by nothing.</param>
/// <param name="SayNumber">The number is always said, never the name: for a figure a newcomer doesn't know by name. Read by nothing.</param>
public sealed record CourseVariable(string Id, double Value, string Label, string? Unit = null, string? Source = null, string? Note = null, string? Spoken = null, bool SayNumber = false);

/// <summary>
/// The variables of one course, put into its files as they are read, before anything checks them, so the grader and the pages see plain numbers and texts.
/// Where a number stands, "$vy" is the variable's value. Inside a text, "{vy}" is its value in figures ("75"), "{vy:words}" in words as the
/// instructor says it ("seventy five"), and "{vy:Words}" the same at the start of a sentence.
/// </summary>
public sealed partial class CourseVariables
{
    private static readonly JsonSerializerOptions Strict = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
    };

    private readonly Dictionary<string, CourseVariable> _byId;

    public static CourseVariables None { get; } = new([]);

    /// <exception cref="InvalidDataException">An id is malformed or used twice.</exception>
    public CourseVariables(IReadOnlyList<CourseVariable> variables)
    {
        All = variables;
        if (variables.FirstOrDefault(v => !PlainId().IsMatch(v.Id)) is { } odd) throw new InvalidDataException($"The variable id '{odd.Id}' must be lower-case letters, digits, and hyphens.");
        if (variables.GroupBy(v => v.Id).FirstOrDefault(g => g.Count() > 1) is { } twice) throw new InvalidDataException($"The variable '{twice.Key}' is declared twice.");

        _byId = variables.ToDictionary(v => v.Id);
    }

    public IReadOnlyList<CourseVariable> All { get; }

    /// <exception cref="InvalidDataException">The file is malformed.</exception>
    public static CourseVariables Read(Stream json, string name)
    {
        try
        {
            return new CourseVariables(JsonSerializer.Deserialize<List<CourseVariable>>(json, Strict) ?? []);
        }
        catch (Exception e) when (e is JsonException or InvalidDataException)
        {
            throw new InvalidDataException($"{name}: {e.Message}", e);
        }
    }

    /// <summary>One of the course's files with every variable put in, as JSON text.</summary>
    /// <exception cref="InvalidDataException">The file isn't JSON, or names a variable the course doesn't declare.</exception>
    public string Resolve(Stream json, string name)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{name}: {e.Message}", e);
        }

        if (root is null) throw new InvalidDataException($"{name} is empty.");

        try
        {
            return ((JsonNode?)Resolved(root) ?? root).ToJsonString();
        }
        catch (InvalidDataException e)
        {
            throw new InvalidDataException($"{name}: {e.Message}", e);
        }
    }

    /// <exception cref="InvalidDataException">It names a variable the course doesn't declare.</exception>
    public string Text(string text) => text.Contains('{', StringComparison.Ordinal) ? InText().Replace(text, Rendered) : text;

    /// <summary>Walks a tree and changes it in place. Returns a replacement only for a node that is itself a value to replace.</summary>
    private JsonValue? Resolved(JsonNode node)
    {
        switch (node)
        {
            case JsonObject obj:
                foreach (var (key, child) in obj.ToList())
                    if (child is not null && Resolved(child) is { } replaced) obj[key] = replaced;
                return null;
            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                    if (array[i] is { } child && Resolved(child) is { } replaced) array[i] = replaced;
                return null;
            case JsonValue value when value.TryGetValue<string>(out var text):
                if (text.StartsWith('$')) return JsonValue.Create(Find(text[1..]).Value);
                var rendered = Text(text);
                return ReferenceEquals(rendered, text) ? null : JsonValue.Create(rendered);
            default:
                return null;
        }
    }

    private string Rendered(Match match)
    {
        var variable = Find(match.Groups["id"].Value);
        return match.Groups["form"].Value switch
        {
            "" => variable.Value.ToString("0.###", CultureInfo.InvariantCulture),
            "words" => NumberWords.Of(Whole(variable)),
            "Words" => NumberWords.Capitalized(Whole(variable)),
            var form => throw new InvalidDataException($"'{{{variable.Id}:{form}}}' asks for a form there isn't: use '{{{variable.Id}}}', '{{{variable.Id}:words}}', or '{{{variable.Id}:Words}}'."),
        };
    }

    private static int Whole(CourseVariable variable) =>
        variable.Value == Math.Floor(variable.Value) && variable.Value is >= 0 and < 10000
            ? (int)variable.Value
            : throw new InvalidDataException($"The variable '{variable.Id}' can't be written in words: only whole numbers from 0 to 9999 can.");

    private CourseVariable Find(string id) =>
        _byId.TryGetValue(id, out var variable) ? variable : throw new InvalidDataException($"There is no variable named '{id}'.");

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex PlainId();

    /// <summary>A variable inside a text. Anything else in braces is left as written.</summary>
    [GeneratedRegex(@"\{(?<id>[a-z0-9]+(?:-[a-z0-9]+)*)(?::(?<form>[A-Za-z]+))?\}")]
    private static partial Regex InText();
}
