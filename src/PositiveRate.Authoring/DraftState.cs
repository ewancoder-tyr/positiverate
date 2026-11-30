using System.Globalization;

namespace PositiveRate.Authoring;

/// <summary>
/// What the constructor remembers of a course being worked on that is not the course's own: the version last published.
/// Kept beside the courses, never inside one, so a course made here cannot be told from one written by hand.
/// </summary>
public sealed class DraftState(DraftFolders folders)
{
    /// <summary>Null when the course was never published.</summary>
    public int? Published(string id) => File.Exists(FileOf(id)) && int.TryParse(File.ReadAllText(FileOf(id)), NumberStyles.None, CultureInfo.InvariantCulture, out var version) ? version : null;

    public void SetPublished(string id, int version)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FileOf(id))!);
        File.WriteAllText(FileOf(id), version.ToString(CultureInfo.InvariantCulture));
    }

    public void Forget(string id)
    {
        if (File.Exists(FileOf(id))) File.Delete(FileOf(id));
    }

    /// <summary>
    /// The version the next publishing gives: one above the last published, or the manifest's own when that is higher or nothing was
    /// published yet.
    /// </summary>
    public int NextVersion(string id, int? written) => Math.Max(written ?? 1, (Published(id) ?? 0) + 1);

    private string FileOf(string id) => Path.Combine(folders.StateFolder, Path.GetFileName(folders.Of(id)) + ".published");
}
