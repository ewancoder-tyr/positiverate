namespace PositiveRate.Authoring;

/// <summary>
/// The folders of the courses being worked on: one per course, named by its id, in the host's <see cref="IDraftPlace"/>.
/// The one place a draft's path is made: an id is checked before it becomes part of one.
/// </summary>
public sealed class DraftFolders(IDraftPlace place)
{
    /// <summary>An id is a folder's name and part of an address.</summary>
    public const int LongestId = 64;

    private string Root => Path.GetFullPath(place.Folder);

    /// <summary>What the constructor remembers of the courses, kept beside them. A folder that begins with a dot is never a course.</summary>
    public string StateFolder => Path.Combine(Root, ".state");

    /// <summary>Sorted. A folder that begins with a dot is the constructor's own work, not a course.</summary>
    public IReadOnlyList<string> Ids() => Directory.Exists(Root)
        ? [.. Directory.GetDirectories(Root).Select(Path.GetFileName).OfType<string>().Where(IsId).Order(StringComparer.Ordinal)]
        : [];

    public static bool IsId(string id) => id.Length <= LongestId && CourseIds.IsPlain(id);

    /// <summary>Where the course of an id lies or would lie.</summary>
    /// <exception cref="AuthoringException">The id is not a course id.</exception>
    public string Of(string id) => IsId(id)
        ? Path.Combine(Root, id)
        : throw AuthoringException.Invalid($"A course's id {CourseIds.Rule}, and is at most {LongestId} characters.");

    /// <exception cref="AuthoringException">No course of that id is being worked on.</exception>
    public string Existing(string id) => IsId(id) && Directory.Exists(Path.Combine(Root, id)) ? Path.Combine(Root, id) : throw AuthoringException.NotFound();

    /// <summary>A file beside the courses that does not exist yet, for something written whole before it is sent.</summary>
    public string WorkFile()
    {
        Directory.CreateDirectory(Root);
        return Path.Combine(Root, $".work-{Guid.NewGuid():N}.tmp");
    }

    /// <summary>A fresh folder beside the courses, for work that is moved into place when it is whole, or deleted.</summary>
    public string Work()
    {
        var work = Path.Combine(Root, $".work-{Guid.NewGuid():N}");
        Directory.CreateDirectory(work);
        return work;
    }
}
