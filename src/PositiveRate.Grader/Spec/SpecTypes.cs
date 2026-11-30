using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace PositiveRate.Grader;

/// <summary>Names a kind of check, condition, or pattern as exercises write it in JSON, with a one-line description for people building exercises.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class SpecTypeAttribute(string name, string summary) : Attribute
{
    public string Name { get; } = name;
    public string Summary { get; } = summary;
}

public sealed record SpecTypeInfo(string Name, string Summary, Type Type);

/// <summary>
/// Every kind of check, condition, and pattern, found by its <see cref="SpecTypeAttribute"/>.
/// A new kind is one new class: nothing else needs to list it.
/// </summary>
public static class SpecTypes
{
    private static readonly Dictionary<Type, (string Discriminator, IReadOnlyList<SpecTypeInfo> Kinds)> Families = new()
    {
        [typeof(CheckSpec)] = ("type", Find(typeof(CheckSpec))),
        [typeof(ConditionSpec)] = ("op", Find(typeof(ConditionSpec))),
        [typeof(TaskPattern)] = ("kind", Find(typeof(TaskPattern))),
    };

    private static readonly Dictionary<Type, string> Names = Families.Values.SelectMany(f => f.Kinds).ToDictionary(k => k.Type, k => k.Name);

    public static IReadOnlyList<SpecTypeInfo> Checks => Families[typeof(CheckSpec)].Kinds;

    public static IReadOnlyList<SpecTypeInfo> Conditions => Families[typeof(ConditionSpec)].Kinds;

    public static IReadOnlyList<SpecTypeInfo> Patterns => Families[typeof(TaskPattern)].Kinds;

    public static string NameOf(Type type) => Names[type];

    private static List<SpecTypeInfo> Find(Type family) => typeof(SpecTypes).Assembly.GetTypes()
        .Where(t => !t.IsAbstract && family.IsAssignableFrom(t))
        .Select(t => t.GetCustomAttribute<SpecTypeAttribute>() is { } named
            ? new SpecTypeInfo(named.Name, named.Summary, t)
            : throw new InvalidOperationException($"{t.Name} needs a SpecType attribute."))
        .OrderBy(k => k.Name, StringComparer.Ordinal)
        .ToList();

    /// <summary>Tells the JSON reader which class each "type", "op", or "kind" value stands for.</summary>
    internal static void AddPolymorphism(JsonTypeInfo info)
    {
        if (!Families.TryGetValue(info.Type, out var family)) return;

        info.PolymorphismOptions = new JsonPolymorphismOptions
        {
            TypeDiscriminatorPropertyName = family.Discriminator,
            UnknownDerivedTypeHandling = JsonUnknownDerivedTypeHandling.FailSerialization,
        };
        foreach (var kind in family.Kinds) info.PolymorphismOptions.DerivedTypes.Add(new JsonDerivedType(kind.Type, kind.Name));
    }
}

/// <summary>Reads and writes exercises. Reading is strict: an unknown kind, field, or property is an error, not something to find out in flight.</summary>
public static class SyllabusJson
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        AllowOutOfOrderMetadataProperties = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { SpecTypes.AddPolymorphism } },
    };

    /// <exception cref="InvalidDataException">The exercise is malformed. The message says what and where.</exception>
    public static ExerciseSpec Read(Stream json, string name, IReadOnlyDictionary<string, TaskSpec>? entries = null)
    {
        ExerciseSpec? spec;
        try
        {
            spec = JsonSerializer.Deserialize<ExerciseSpec>(json, Options);
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"Exercise {name}: {e.Message}", e);
        }

        if (spec is null) throw new InvalidDataException($"Exercise {name} is empty.");

        spec = WithParts(spec, name, entries);

        var problems = SpecValidator.Problems(spec);
        return problems.Count == 0 ? spec : throw new InvalidDataException($"Exercise {name}: {string.Join(" ", problems)}");
    }

    /// <summary>Gives every exercise its parts, and each part that names an entry its opening task, placed first among the part's tasks.</summary>
    private static ExerciseSpec WithParts(ExerciseSpec spec, string name, IReadOnlyDictionary<string, TaskSpec>? entries)
    {
        if (spec.Parts.Count > 0 && spec.Entry is not null) throw new InvalidDataException($"Exercise {name}: with parts, the entry belongs on each part.");

        var whole = spec.Parts.Count == 0;
        var parts = whole ? [new PartSpec { Id = PartSpec.Whole, Title = "", Entry = spec.Entry, Tasks = spec.Tasks.Select(t => t.Id).ToList() }] : spec.Parts;

        var listed = parts.SelectMany(p => p.Tasks).ToList();
        if (listed.Count != listed.Distinct().Count() || listed.Count != spec.Tasks.Count || listed.Any(id => spec.Tasks.All(t => t.Id != id)))
            throw new InvalidDataException($"Exercise {name}: every task must be in exactly one part.");

        var tasks = new List<TaskSpec>();
        var read = new List<PartSpec>();
        foreach (var part in parts)
        {
            var ids = part.Tasks.ToList();
            if (part.Entry is { } entry)
            {
                if (entries is null || !entries.TryGetValue(entry, out var opening)) throw new InvalidDataException($"Exercise {name}: there is no shared opening task named '{entry}'.");

                // One part keeps the opening's own id. With several, each part's opening needs its own.
                opening = opening with { Id = whole ? opening.Id : $"{part.Id}-{opening.Id}", Opening = true };
                tasks.Add(opening);
                ids.Insert(0, opening.Id);
            }

            tasks.AddRange(part.Tasks.Select(id => spec.Tasks.First(t => t.Id == id)));
            read.Add(part with { Tasks = ids });
        }

        return spec with { Tasks = tasks, Parts = read };
    }

    public static ExerciseSpec Read(string json, string name, IReadOnlyDictionary<string, TaskSpec>? entries = null)
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json));
        return Read(stream, name, entries);
    }

    /// <summary>The shared opening tasks, by name. An exercise takes one with its 'entry'.</summary>
    /// <exception cref="InvalidDataException">The file is malformed.</exception>
    public static IReadOnlyDictionary<string, TaskSpec> ReadEntries(Stream json, string name)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, TaskSpec>>(json, Options) ?? throw new InvalidDataException($"{name} is empty.");
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{name}: {e.Message}", e);
        }
    }
}
