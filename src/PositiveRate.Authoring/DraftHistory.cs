using System.Globalization;
using System.Text.Json;

namespace PositiveRate.Authoring;

/// <summary>One change to one file. Before or After is null where the file was not there.</summary>
public sealed record DraftChange(string Path, string? Before, string? After);

/// <summary>
/// The last changes made to a course being worked on, so each can be undone and done again. It keeps changes, not copies of the
/// course: one file's text before and after, per step, the last <see cref="Steps"/> of them. It lies beside the courses, never in one.
/// A new change after an undo drops what was undone, as in any editor.
/// </summary>
public sealed class DraftHistory(DraftFolders folders)
{
    /// <summary>How many changes are kept for a course.</summary>
    public const int Steps = 100;

    private const string Cursor = "cursor";

    public void Record(string id, DraftChange change)
    {
        if (change.Before == change.After) return;

        var folder = Folder(id);
        Directory.CreateDirectory(folder);
        var at = At(folder);
        // What was undone and not done again is gone once something new is done.
        foreach (var later in Numbers(folder).Where(n => n > at)) File.Delete(Entry(folder, later));
        File.WriteAllText(Entry(folder, at + 1), JsonSerializer.Serialize(change));
        Move(folder, at + 1);
        foreach (var old in Numbers(folder).Where(n => n <= at + 1 - Steps)) File.Delete(Entry(folder, old));
    }

    /// <summary>Null when there is nothing to undo.</summary>
    public DraftChange? ToUndo(string id) => Read(Folder(id), At(Folder(id)));

    /// <summary>Null when there is nothing to redo.</summary>
    public DraftChange? ToRedo(string id) => Read(Folder(id), At(Folder(id)) + 1);

    /// <summary>Called once the change <see cref="ToUndo"/> gave was taken back.</summary>
    public void Undone(string id) => Move(Folder(id), At(Folder(id)) - 1);

    /// <summary>Called once the change <see cref="ToRedo"/> gave was made again.</summary>
    public void Redone(string id) => Move(Folder(id), At(Folder(id)) + 1);

    public void Forget(string id)
    {
        if (Directory.Exists(Folder(id))) Directory.Delete(Folder(id), recursive: true);
    }

    private string Folder(string id) => Path.Combine(folders.StateFolder, Path.GetFileName(folders.Of(id)) + ".history");

    private static string Entry(string folder, int number) => Path.Combine(folder, number.ToString("D8", CultureInfo.InvariantCulture) + ".json");

    /// <summary>The number of the last change that stands: those above it were undone.</summary>
    private static int At(string folder) =>
        File.Exists(Path.Combine(folder, Cursor)) && int.TryParse(File.ReadAllText(Path.Combine(folder, Cursor)), NumberStyles.None, CultureInfo.InvariantCulture, out var at) ? at : 0;

    private static void Move(string folder, int at) => File.WriteAllText(Path.Combine(folder, Cursor), at.ToString(CultureInfo.InvariantCulture));

    private static List<int> Numbers(string folder) => [.. Directory.GetFiles(folder, "*.json")
        .Select(file => int.TryParse(Path.GetFileNameWithoutExtension(file), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0)
        .Where(number => number > 0)];

    private static DraftChange? Read(string folder, int number) =>
        number > 0 && File.Exists(Entry(folder, number)) ? JsonSerializer.Deserialize<DraftChange>(File.ReadAllText(Entry(folder, number))) : null;
}
