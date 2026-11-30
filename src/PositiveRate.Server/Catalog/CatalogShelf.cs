namespace PositiveRate.Server;

/// <summary>What a catalog course is to this school, as the API says it.</summary>
public static class CatalogCourseStates
{
    /// <summary>Not installed, and this school can take it.</summary>
    public const string Available = "available";

    /// <summary>Installed, in the catalog's version or a later one.</summary>
    public const string Installed = "installed";

    /// <summary>Installed in an earlier version than the catalog's.</summary>
    public const string Update = "update";

    /// <summary>Installed in both course folders, with a later version in the catalog: no update is offered until one copy is removed.</summary>
    public const string Twice = "twice";

    /// <summary>Not installed, and every published version is written for a newer school than this one.</summary>
    public const string NewerSchool = "newerSchool";
}

/// <summary>One course of the catalog as the Courses page shows it: the version this school is offered, and what the school has of it.</summary>
/// <param name="Version">The version offered: the newest this school can read. For <see cref="CatalogCourseStates.NewerSchool"/>, the newest published.</param>
/// <param name="Official">Whether the course is ours. The catalog says so.</param>
/// <param name="Size">The download's size in bytes.</param>
/// <param name="State">One of <see cref="CatalogCourseStates"/>.</param>
/// <param name="InstalledVersion">The version the school teaches now. Null when the course is not installed.</param>
/// <param name="LaterVersion">A version later than the one offered, which needs a newer school. Null when there is none.</param>
/// <param name="UpdatedAt">When the version offered was published: the page sorts by it.</param>
/// <param name="AddedAt">When the course's first version was published: the page sorts by it.</param>
public sealed record CatalogCourse(
    string Id, int Version, string Title, string Summary, string Author, string Aircraft, int Stages, int Lessons, bool Official, long Size, string State,
    DateTimeOffset UpdatedAt, DateTimeOffset AddedAt,
    string? AircraftName = null, string? Licence = null, int? InstalledVersion = null, int? LaterVersion = null, bool Unfinished = false);

/// <param name="State">One of <see cref="CatalogStates"/>.</param>
/// <param name="Courses">The courses offered, ours first. Empty unless the state is ok.</param>
/// <param name="Host">The host the list comes from. Null when the school has no catalog.</param>
/// <param name="Problem">Why the catalog could not be read, when it could not.</param>
public sealed record CatalogResponse(string State, IReadOnlyList<CatalogCourse> Courses, string? Host = null, string? Problem = null);

/// <summary>The catalog's courses beside what the school has installed. Built on every request: only the catalog's index is kept between them.</summary>
public sealed class CatalogShelf(CatalogAddress address, CatalogReader reader, CourseLibrary library)
{
    public async Task<CatalogResponse> ReadAsync(bool fresh, CancellationToken ct)
    {
        var reading = await reader.ReadAsync(fresh, ct);
        return new CatalogResponse(reading.State, reading.Index is { } index ? Courses(index.Finished()) : [], address.Host, reading.Problem);
    }

    private List<CatalogCourse> Courses(CatalogIndex index)
    {
        var offered = index.Offer(CourseFormat.Current);
        // A course whose every version is too new is not offered; it is shown all the same, so the student knows it is there.
        var tooNew = CatalogIndex.InOrder(index.Courses.Select(c => c.Id).Distinct().Except(offered.Select(c => c.Id)).Select(id => index.Latest(id)!));
        return [.. offered.Select(entry => Course(index, entry, index.Latest(entry.Id)!)), .. tooNew.Select(entry => Course(index, entry, entry))];
    }

    private CatalogCourse Course(CatalogIndex index, CatalogEntry entry, CatalogEntry latest)
    {
        var added = index.Courses.Where(c => c.Id == entry.Id).Min(c => c.PublishedAt);
        var readable = entry.Format <= CourseFormat.Current;
        var installed = library.Find(entry.Id)?.Manifest.Version;
        var state = installed is not { } version ? (readable ? CatalogCourseStates.Available : CatalogCourseStates.NewerSchool)
            : !readable || entry.Version <= version ? CatalogCourseStates.Installed
            : library.Duplicate(entry.Id) is null ? CatalogCourseStates.Update
            : CatalogCourseStates.Twice;
        return new CatalogCourse(
            entry.Id, entry.Version, entry.Title, entry.Summary, entry.Author, entry.Aircraft, entry.Stages, entry.Lessons, entry.Official, entry.Size, state,
            entry.PublishedAt, added, entry.AircraftName, entry.Licence, installed, !readable || latest.Version > entry.Version ? latest.Version : null, entry.Unfinished);
    }
}
