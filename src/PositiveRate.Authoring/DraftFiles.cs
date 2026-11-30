using System.Text;
using System.Text.Json;

namespace PositiveRate.Authoring;

/// <param name="Path">Its path within the course, with forward slashes: <c>lessons/takeoff.json</c>.</param>
/// <param name="Kind">The kind of file it is, as the engine's description names it: <c>lessons/*.json</c>.</param>
public sealed record DraftFile(string Path, string Kind);

public sealed record DraftFileText(string Path, string Kind, string Text);

public sealed record SaveFileRequest(string Text);

/// <summary>
/// The JSON files of a course being worked on. Only a file a course can hold (<see cref="CourseLayout"/>) is ever touched, by a path
/// that is checked before it is used. The text written must be JSON; whether it makes a course a school takes is the reader's to
/// say afterwards.
/// </summary>
public sealed class DraftFiles(DraftFolders folders, DraftHistory history)
{
    /// <summary>Far above any lesson or exercise, far below what would be a mistake.</summary>
    public const int LargestBytes = 2 * 1024 * 1024;

    public IReadOnlyList<DraftFile> All(string id)
    {
        var folder = folders.Existing(id);
        return [.. Directory.GetFiles(folder, "*.json", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(folder, file).Replace('\\', '/'))
            .Select(path => (Path: path, Kind: CourseLayout.Find(path)))
            .Where(file => file.Kind is not null && !CourseJunk.Is(Path.GetFileName(file.Path)))
            .Select(file => new DraftFile(file.Path, file.Kind!.Path))
            .OrderBy(file => file.Path, StringComparer.Ordinal)];
    }

    /// <exception cref="AuthoringException">There is no such course or file.</exception>
    public DraftFileText Read(string id, string path)
    {
        var (file, kind) = Resolve(id, path);
        return File.Exists(file) ? new DraftFileText(path, kind.Path, File.ReadAllText(file)) : throw AuthoringException.NotFound();
    }

    /// <exception cref="AuthoringException">There is no such course, the path is not a file a course holds, or the text is not JSON.</exception>
    public void Write(string id, string path, string text)
    {
        var (file, _) = Resolve(id, path);
        if (Encoding.UTF8.GetByteCount(text) > LargestBytes) throw AuthoringException.Invalid($"A file of a course is at most {LargestBytes / (1024 * 1024)} MB.");
        try
        {
            using var parsed = JsonDocument.Parse(text);
        }
        catch (JsonException e)
        {
            throw AuthoringException.Invalid($"Not saved: this is not JSON. {e.Message}");
        }

        var after = text.EndsWith('\n') ? text : text + "\n";
        var before = File.Exists(file) ? File.ReadAllText(file) : null;
        Put(file, after);
        history.Record(id, new DraftChange(path, before, after));
    }

    /// <summary>A file every course must have is not deleted.</summary>
    /// <exception cref="AuthoringException">There is no such course or file, or every course needs it.</exception>
    public void Delete(string id, string path)
    {
        var (file, kind) = Resolve(id, path);
        if (kind.Required) throw AuthoringException.Invalid($"Every course has a {kind.Path}.");
        if (!File.Exists(file)) throw AuthoringException.NotFound();

        var before = File.ReadAllText(file);
        File.Delete(file);
        history.Record(id, new DraftChange(path, before, null));
    }

    /// <returns>The path of the file put back as it was, or null when there was nothing to undo.</returns>
    public string? Undo(string id)
    {
        folders.Existing(id);
        if (history.ToUndo(id) is not { } change) return null;

        Put(Resolve(id, change.Path).File, change.Before);
        history.Undone(id);
        return change.Path;
    }

    /// <returns>The path of the file changed again, or null when there was nothing to redo.</returns>
    public string? Redo(string id)
    {
        folders.Existing(id);
        if (history.ToRedo(id) is not { } change) return null;

        Put(Resolve(id, change.Path).File, change.After);
        history.Redone(id);
        return change.Path;
    }

    /// <summary>Null deletes the file. A text is written whole beside the file and moved over it, so a failure leaves the file as it was.</summary>
    private static void Put(string file, string? text)
    {
        if (text is null)
        {
            File.Delete(file);
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var beside = file + ".saving";
        File.WriteAllText(beside, text);
        File.Move(beside, file, overwrite: true);
    }

    /// <summary>Checks a path before it becomes a file: it must be a file of the layout, with a plain name when in a folder of files.</summary>
    private (string File, CourseFileKind Kind) Resolve(string id, string path)
    {
        var folder = folders.Existing(id);
        var kind = CourseLayout.Find(path) ?? throw AuthoringException.Invalid($"'{path}' is not a file a course holds.");
        if (path.Contains('/') && !CourseIds.IsPlain(Path.GetFileNameWithoutExtension(path)))
            throw AuthoringException.Invalid($"A file's name {CourseIds.Rule}, before .json.");

        var file = Path.GetFullPath(Path.Combine(folder, path.Replace('/', Path.DirectorySeparatorChar)));
        if (!file.StartsWith(Path.GetFullPath(folder) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw AuthoringException.Invalid($"'{path}' is not a file a course holds.");

        return (file, kind);
    }
}
