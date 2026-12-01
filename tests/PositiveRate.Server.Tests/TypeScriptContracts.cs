using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server.Tests;

/// <summary>
/// Writes the web app's TypeScript types from the C# types the API sends and accepts, following the same rules the JSON serializer does:
/// camel-case names, nulls left out, enums as hyphenated words, and "type", "op", and "kind" choosing between the kinds of check, condition, and pattern.
/// </summary>
public sealed class TypeScriptContracts
{
    private static readonly Dictionary<Type, (string Discriminator, IReadOnlyList<SpecTypeInfo> Kinds)> Families = new()
    {
        [typeof(CheckSpec)] = ("type", SpecTypes.Checks),
        [typeof(ConditionSpec)] = ("op", SpecTypes.Conditions),
        [typeof(TaskPattern)] = ("kind", SpecTypes.Patterns),
    };

    private readonly SortedDictionary<string, string> _declarations = new(StringComparer.Ordinal);
    private readonly NullabilityInfoContext _nullability = new();

    public static string Generate(IEnumerable<Type> roots)
    {
        var contracts = new TypeScriptContracts();
        foreach (var root in roots) contracts.Name(root);

        var text = new StringBuilder();
        text.Append("// Generated from the server's C# types. Don't edit: change the C# type, then run\n");
        text.Append("//   UPDATE_SNAPSHOTS=1 dotnet test tests/PositiveRate.Server.Tests --filter Contracts\n");
        foreach (var declaration in contracts._declarations.Values) text.Append('\n').Append(declaration).Append('\n');
        return text.ToString();
    }

    /// <summary>The TypeScript spelling of a type, declaring it first if it needs a declaration.</summary>
    private string Name(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(string) || type == typeof(TelemetryField) || type == typeof(DateTimeOffset)) return "string";
        if (type == typeof(bool)) return "boolean";
        if (type == typeof(int) || type == typeof(long) || type == typeof(double)) return "number";
        if (DictionaryValue(type) is { } value) return $"Record<string, {Name(value)}>";
        if (ElementOf(type) is { } element) return $"{Wrapped(Name(element))}[]";

        if (!_declarations.ContainsKey(type.Name))
        {
            // Reserved before it is built, so a type that refers to itself doesn't recurse for ever.
            _declarations[type.Name] = "";
            _declarations[type.Name] = type.IsEnum ? Union(type) : Families.ContainsKey(type) ? Family(type) : Interface(type, null);
        }

        return type.Name;
    }

    private static string Wrapped(string name) => name.Contains('|', StringComparison.Ordinal) ? $"({name})" : name;

    private static Type? DictionaryValue(Type type) => type.GetInterfaces().Append(type)
        .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>))?.GetGenericArguments()[1];

    private static Type? ElementOf(Type type) => type == typeof(string) || !typeof(IEnumerable).IsAssignableFrom(type)
        ? null
        : type.GetInterfaces().Append(type).First(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>)).GetGenericArguments()[0];

    private static string Union(Type type) =>
        $"export type {type.Name} = {string.Join(" | ", Enum.GetNames(type).Select(n => $"'{JsonNamingPolicy.KebabCaseLower.ConvertName(n)}'"))};";

    private string Family(Type type)
    {
        var (discriminator, kinds) = Families[type];
        foreach (var kind in kinds) _declarations[kind.Type.Name] = $"/** {kind.Summary} */\n" + Interface(kind.Type, $"  {discriminator}: '{kind.Name}';");
        return $"export type {type.Name} = {string.Join(" | ", kinds.Select(k => k.Type.Name))};";
    }

    private string Interface(Type type, string? firstLine)
    {
        var defaulted = type.GetConstructors().SelectMany(c => c.GetParameters()).Where(p => p.HasDefaultValue).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var constructed = type.GetConstructors().SelectMany(c => c.GetParameters()).Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var lines = new List<string>();
        if (firstLine is not null) lines.Add(firstLine);

        foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<JsonIgnoreAttribute>() is { Condition: not JsonIgnoreCondition.Never } || property.GetIndexParameters().Length > 0) continue;

            var set = constructed.Contains(property.Name) || property.SetMethod is not null;
            if (!set) continue; // Computed from the others, so it is never written.

            var nullability = _nullability.Create(property);
            var nullable = Nullable.GetUnderlyingType(property.PropertyType) is not null || nullability.ReadState == NullabilityState.Nullable;
            // Left out of the JSON: a null, a constructor argument with a default, or a property the exercise file may omit.
            // A property the server always writes, though a file may leave it out, is never missing for the web app.
            var always = property.GetCustomAttribute<JsonIgnoreAttribute>()?.Condition == JsonIgnoreCondition.Never;
            var optional = !always && (nullable || defaulted.Contains(property.Name)
                || (!constructed.Contains(property.Name) && property.GetCustomAttribute<RequiredMemberAttribute>() is null));
            var name = Name(property.PropertyType);
            // A null among a map's values is written, unlike a null property, so the page must expect it.
            if (DictionaryValue(property.PropertyType) is not null && nullability.GenericTypeArguments is [_, { ReadState: NullabilityState.Nullable }]) name = $"{name[..^1]} | null>";
            lines.Add($"  {JsonNamingPolicy.CamelCase.ConvertName(property.Name)}{(optional ? "?" : "")}: {name};");
        }

        return $"export interface {type.Name} {{\n{string.Join('\n', lines)}\n}}";
    }
}
