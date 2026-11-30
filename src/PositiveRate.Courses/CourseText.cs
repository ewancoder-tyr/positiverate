using System.Text.Json;

namespace PositiveRate.Courses;

/// <summary>
/// Checks every file of a course as plain JSON before anything reads it as what it is. A course is untrusted, so what no reader
/// expects is refused here once, for every kind of file: a null in a list, a link that isn't a web address, and a number too large
/// to be a number.
/// </summary>
public static class CourseText
{
    /// <returns>The file as it was given.</returns>
    /// <exception cref="InvalidDataException">The file isn't JSON, or holds something no course may hold. The message names the file.</exception>
    public static byte[] Checked(byte[] json, string name)
    {
        try
        {
            using var stream = new MemoryStream(json);
            using var document = JsonDocument.Parse(stream);
            return Problem(document.RootElement) is { } problem ? throw new InvalidDataException($"{name}: {problem}") : json;
        }
        catch (JsonException e)
        {
            throw new InvalidDataException($"{name}: {e.Message}", e);
        }
    }

    private static string? Problem(JsonElement element) => element.ValueKind switch
    {
        JsonValueKind.Array => element.EnumerateArray()
            .Select(item => item.ValueKind == JsonValueKind.Null ? "a list has an empty item (null)." : Problem(item))
            .FirstOrDefault(problem => problem is not null),
        JsonValueKind.Object => element.EnumerateObject()
            // The reader takes "Url" for "url", so the check does too.
            .Select(property => property.Name.Equals("url", StringComparison.OrdinalIgnoreCase) && !IsWebAddress(property.Value)
                ? $"the link '{property.Value}' must be a web address that begins with http:// or https://."
                : Problem(property.Value))
            .FirstOrDefault(problem => problem is not null),
        // A number too large to hold reads as infinity, which no page can be sent and nothing can be graded against.
        JsonValueKind.Number when !element.TryGetDouble(out var number) || !double.IsFinite(number) => $"the number {Short(element.GetRawText())} is too large.",
        _ => null,
    };

    private static string Short(string text) => text.Length <= 24 ? text : text[..24] + "...";

    private static bool IsWebAddress(JsonElement value) =>
        value.ValueKind == JsonValueKind.String && Uri.TryCreate(value.GetString(), UriKind.Absolute, out var address) && (address.Scheme == Uri.UriSchemeHttp || address.Scheme == Uri.UriSchemeHttps);
}
