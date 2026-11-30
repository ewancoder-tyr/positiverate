namespace PositiveRate.Authoring;

/// <summary>
/// The smallest course worth starting from: one stage, one section, a lesson that is read and a lesson that is flown.
/// Its files are the ones in the Template folder of this project, kept as files so they can be read and tried like any course.
/// </summary>
public static class CourseTemplate
{
    private const string Prefix = "Template/";

    public static void WriteTo(string folder)
    {
        var assembly = typeof(CourseTemplate).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            var file = Path.Combine(folder, name[Prefix.Length..].Replace('\\', '/'));
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var from = assembly.GetManifestResourceStream(name)!;
            using var to = File.Create(file);
            from.CopyTo(to);
        }
    }
}
