namespace PositiveRate.Publishing;

/// <summary>
/// The catalog as files in one folder, which any static web server can serve: the index (<see cref="CatalogIndex.FileName"/>) and beside it one
/// archive per published version of a course. The index is the only record of what is published. A reader never sees a half-written file:
/// each is written under another name and moved into place, the archive before the index that lists it.
/// </summary>
public sealed class CatalogFolder(string folder)
{
    private const string LockFile = ".publishing";

    public string Folder { get; } = Path.GetFullPath(folder);

    private string IndexFile => Path.Combine(Folder, CatalogIndex.FileName);

    /// <summary>The name of a version's archive, which is also its address relative to the index.</summary>
    public static string ArchiveName(string id, int version) => $"{id}-{version}.zip";

    /// <summary>The index as it stands. A catalog nothing was published to is empty.</summary>
    /// <exception cref="InvalidDataException">The index is there and can't be used.</exception>
    public CatalogIndex Read()
    {
        if (!File.Exists(IndexFile)) return CatalogIndex.Empty;

        using var file = File.OpenRead(IndexFile);
        return CatalogIndex.Read(file);
    }

    /// <summary>
    /// Claims the catalog for one change, until what is returned is disposed, so a second publisher, in this program or another,
    /// never works from an index that is about to change.
    /// </summary>
    /// <exception cref="IOException">Somebody else is changing the catalog.</exception>
    public IDisposable Claim()
    {
        Directory.CreateDirectory(Folder);
        try
        {
            return new FileStream(Path.Combine(Folder, LockFile), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose);
        }
        catch (IOException e)
        {
            throw new IOException("The catalog is being changed by another publish. Try again when it has ended.", e);
        }
    }

    /// <summary>Puts a version's archive into the catalog and lists it. The archive file is moved, so it should be on the catalog's volume.</summary>
    /// <param name="voices">The archives of the voices the entry lists, each named as its entry's address. They are moved in first.</param>
    public void Add(string archive, CatalogEntry entry, IReadOnlyList<string>? voices = null)
    {
        var index = Read();
        foreach (var voice in voices ?? []) File.Move(voice, Path.Combine(Folder, Path.GetFileName(voice)), true);
        File.Move(archive, Path.Combine(Folder, entry.Url), true);
        Write(index with { Format = CatalogIndex.Current, Courses = [.. index.Courses.Where(c => c.Id != entry.Id || c.Version != entry.Version), entry] });
    }

    /// <summary>Takes a version out of the catalog: off the list first, then its archive. False when it was not listed.</summary>
    public bool Remove(string id, int version)
    {
        var index = Read();
        if (index.Courses.FirstOrDefault(c => c.Id == id && c.Version == version) is not { } entry) return false;

        Write(index with { Courses = [.. index.Courses.Where(c => c != entry)] });
        File.Delete(Path.Combine(Folder, ArchiveName(id, version)));
        foreach (var voice in entry.Voices ?? []) File.Delete(Path.Combine(Folder, VoiceArchive.Name(id, version, voice.Id)));
        return true;
    }

    private void Write(CatalogIndex index)
    {
        var beside = IndexFile + ".writing";
        using (var file = File.Create(beside))
        {
            index.Write(file);
            file.Flush(true);
        }

        File.Move(beside, IndexFile, true);
    }
}
