namespace PositiveRate.Authoring;

/// <summary>
/// Puts a course being worked on into the host's school, as it stands now: to be flown (a trial, which changes no version) or as a
/// finished version (publishing). The course being worked on stays where it is: the school gets a copy.
/// </summary>
public sealed class DraftTrial(DraftFolders folders, IAuthoringHost host, DraftState state)
{
    /// <exception cref="AuthoringException">The host has no school to try in, there is no such course, or a school would refuse it as it stands.</exception>
    public async Task TryAsync(string id, CancellationToken ct) => await host.TryAsync(Ready(id, "tried"), ct);

    /// <summary>
    /// Writes the next version into the manifest (<see cref="DraftState.NextVersion"/>), puts the course into the host's school as a
    /// finished version, and remembers it. The only thing that changes a course's version.
    /// </summary>
    public async Task<int> PublishAsync(string id, CancellationToken ct)
    {
        var folder = Ready(id, "published");
        var manifest = ManifestFile.In(folder)!;
        var (before, version) = (manifest.Number("version"), state.NextVersion(id, manifest.Number("version")));
        manifest.Set("version", version).Save();
        try
        {
            await host.PublishAsync(folder, ct);
        }
        catch
        {
            // Not published after all: the course keeps the version it had.
            manifest.Set("version", before).Save();
            throw;
        }

        state.SetPublished(id, version);
        return version;
    }

    private string Ready(string id, string done)
    {
        if (!host.Abilities.TryInSchool) throw AuthoringException.Conflict("There is no school here to try a course in.");

        var folder = folders.Existing(id);
        // Said in the reader's words before anything is packed, so the author is told what to mend and not that an install failed.
        if (CourseReader.Read(folder).Refused is { } refused) throw AuthoringException.Invalid($"The course can't be {done} yet: {refused.Problem}");

        return folder;
    }
}
