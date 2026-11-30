using System.Linq.Expressions;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace PositiveRate.Protocol;

/// <summary>
/// One telemetry field, named as it appears in JSON, read as a number: flags read 1 or 0, and text fields read as unknown.
/// Exercises name fields as data, so a field is looked up once, when the exercise is loaded, and an unknown name fails there.
/// </summary>
[JsonConverter(typeof(TelemetryFieldJsonConverter))]
public sealed class TelemetryField
{
    private static readonly Dictionary<string, TelemetryField> ByName = typeof(TelemetrySample)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Select(p => new TelemetryField(JsonNamingPolicy.CamelCase.ConvertName(p.Name), Compile(p)))
        .ToDictionary(f => f.Name);

    private readonly Func<TelemetrySample, double?> _read;

    private TelemetryField(string name, Func<TelemetrySample, double?> read)
    {
        Name = name;
        _read = read;
    }

    public string Name { get; }

    public static IReadOnlyCollection<TelemetryField> All => ByName.Values;

    public static TelemetryField? Find(string name) => ByName.GetValueOrDefault(name);

    public static TelemetryField Get(string name) =>
        Find(name) ?? throw new ArgumentException($"Unknown telemetry field '{name}'.", nameof(name));

    public double? Read(TelemetrySample sample) => _read(sample);

    public override string ToString() => Name;

    private static Func<TelemetrySample, double?> Compile(PropertyInfo property)
    {
        var sample = Expression.Parameter(typeof(TelemetrySample));
        var value = Expression.Property(sample, property);
        var type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        Expression number;
        if (type == typeof(bool)) number = FlagAsNumber(value);
        else if (type == typeof(double) || type == typeof(int) || type == typeof(long)) number = Expression.Convert(value, typeof(double?));
        else return _ => null;

        return Expression.Lambda<Func<TelemetrySample, double?>>(number, sample).Compile();
    }

    private static Expression FlagAsNumber(Expression value)
    {
        Expression AsNumber(Expression flag) =>
            Expression.Convert(Expression.Condition(flag, Expression.Constant(1.0), Expression.Constant(0.0)), typeof(double?));

        return value.Type == typeof(bool)
            ? AsNumber(value)
            : Expression.Condition(Expression.Property(value, "HasValue"), AsNumber(Expression.Property(value, "Value")), Expression.Constant(null, typeof(double?)));
    }
}

public sealed class TelemetryFieldJsonConverter : JsonConverter<TelemetryField>
{
    public override TelemetryField Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var name = reader.GetString();
        return (name is null ? null : TelemetryField.Find(name)) ?? throw new JsonException($"Unknown telemetry field '{name}'.");
    }

    public override void Write(Utf8JsonWriter writer, TelemetryField value, JsonSerializerOptions options) => writer.WriteStringValue(value.Name);
}
