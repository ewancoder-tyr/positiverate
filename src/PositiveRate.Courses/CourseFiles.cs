namespace PositiveRate.Courses;

/// <summary>
/// The pictures in a course's images folder. A course is untrusted, so a picture is only ever a picture: its name must be plain,
/// its type one of a short list, and it is served so that a browser shows it and never runs it.
/// </summary>
public static class CourseFiles
{
    public const string Folder = "images";

    private static readonly Dictionary<string, string> Types = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png", [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".webp"] = "image/webp", [".svg"] = "image/svg+xml",
    };

    public static bool IsPicture(string name) =>
        name.Length > 0 && name[0] != '.' && name.All(c => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_') && Types.ContainsKey(Path.GetExtension(name));

    /// <summary>The name must be one <see cref="IsPicture"/> accepts.</summary>
    public static string TypeOf(string name) => Types[Path.GetExtension(name)];
}
