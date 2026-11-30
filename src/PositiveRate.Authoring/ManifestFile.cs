using System.Text.Json;
using System.Text.Json.Nodes;

namespace PositiveRate.Authoring;

/// <summary>
/// The manifest of a course being worked on, as the text it is: read and changed property by property, so what the constructor does not
/// set stays exactly as its author wrote it, and a manifest with a mistake in it can still be opened.
/// </summary>
public sealed class ManifestFile
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string _file;
    private readonly JsonObject _json;

    private ManifestFile(string file, JsonObject json) => (_file, _json) = (file, json);

    /// <summary>Null when the folder has no manifest that is a JSON object.</summary>
    public static ManifestFile? In(string folder)
    {
        var file = Path.Combine(folder, CoursePackage.ManifestFile);
        try
        {
            return File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject json ? new ManifestFile(file, json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string? Text(string name) => _json[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    public int? Number(string name) => _json[name] is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    public bool Flag(string name) => _json[name] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;

    public CourseOrigin? ClonedFrom => _json["clonedFrom"] is JsonObject from && from["id"] is JsonValue idValue && idValue.TryGetValue<string>(out var id)
        && from["version"] is JsonValue versionValue && versionValue.TryGetValue<int>(out var version) ? new CourseOrigin(id, version) : null;

    public ManifestFile Set(string name, JsonNode? value)
    {
        if (value is null) _json.Remove(name);
        else _json[name] = value;
        return this;
    }

    public void Save() => File.WriteAllText(_file, _json.ToJsonString(Indented) + "\n");
}
