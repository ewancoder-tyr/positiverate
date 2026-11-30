using System.Text.Json;

namespace PositiveRate.Server;

/// <summary>A course of a read-only course folder that the student removed: still on disk, since the school can't move it, but not taught. Title and Version are null when the school could not read it.</summary>
public sealed record HiddenCourse(string Id, string Place, string? Title, int? Version);

/// <summary>
/// A read-only course folder, such as the courses inside an AppImage, can't have a course moved out of it, so removing one is written
/// down here instead, by its folder's name, in the courses folder the school writes to (<see cref="File"/>), and the library passes
/// over it. Showing it again takes it off the list; so does installing a course of that id.
/// A list that can't be read is no list: the courses are shown, never lost.
/// </summary>
public static class HiddenCourses
{
    /// <summary>Its name begins with a dot, so nothing takes it for a course.</summary>
    public const string File = ".hidden-courses.json";

    /// <summary>Empty when there is no folder, no file, or a file that can't be read.</summary>
    public static IReadOnlySet<string> Read(string? folder)
    {
        if (folder is null || !System.IO.File.Exists(Path.Combine(folder, File))) return new HashSet<string>(StringComparer.Ordinal);
        try
        {
            var names = JsonSerializer.Deserialize<string[]>(System.IO.File.ReadAllText(Path.Combine(folder, File))) ?? [];
            return new HashSet<string>(names.Where(name => name is { Length: > 0 }), StringComparer.Ordinal);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new HashSet<string>(StringComparer.Ordinal);
        }
    }

    /// <exception cref="IOException">The list could not be written.</exception>
    public static void Hide(string folder, string name) => Write(folder, [.. Read(folder), name]);

    /// <returns>Whether the name was on the list.</returns>
    /// <exception cref="IOException">The list could not be written.</exception>
    public static bool Show(string folder, string name)
    {
        var names = Read(folder).ToHashSet(StringComparer.Ordinal);
        if (!names.Remove(name)) return false;
        Write(folder, names);
        return true;
    }

    /// <summary>Writes the list whole, beside it first and then moved into place, so it is never read half written. No names, no file.</summary>
    private static void Write(string folder, IEnumerable<string> names)
    {
        var file = Path.Combine(folder, File);
        var sorted = names.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        if (sorted.Length == 0)
        {
            System.IO.File.Delete(file);
            return;
        }

        Directory.CreateDirectory(folder);
        var partial = file + ".tmp";
        System.IO.File.WriteAllText(partial, JsonSerializer.Serialize(sorted));
        System.IO.File.Move(partial, file, true);
    }
}
