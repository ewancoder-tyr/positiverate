using System.Text.Json.Nodes;

namespace PositiveRate.Authoring;

/// <param name="From">The id of the host's course to start from. Left out, the course starts from the template.</param>
/// <param name="Id">The new course's id. Left out with <paramref name="From"/> given, the course keeps its id: it is opened to be changed, not copied.</param>
/// <param name="Title">The new course's title. Left out, the title it starts with.</param>
/// <param name="Author">Who makes the new course. Left out, a new course and a copy have no author yet: a copy never keeps the author of the course it was copied from.</param>
public sealed record StartDraftRequest(string? From = null, string? Id = null, string? Title = null, string? Author = null);

/// <summary>
/// Starts a course to work on: a new one from the template, a copy of one of the host's courses under a new id, or one of the host's
/// courses as it is, to be changed. The course is written whole beside the others and moved into place, so a start that fails leaves nothing.
/// </summary>
public sealed class DraftCreator(DraftFolders folders, IAuthoringHost host, DraftState state, DraftHistory history)
{
    /// <summary>Also the longest name of an author and title of a lesson.</summary>
    public const int LongestTitle = 120;

    public string Start(StartDraftRequest request)
    {
        var source = request.From is null ? null : host.Courses().FirstOrDefault(c => c.Id == request.From) ?? throw AuthoringException.Invalid($"The course '{request.From}' is not installed.");
        var id = request.Id?.Trim() is { Length: > 0 } given ? given : source?.Id ?? throw AuthoringException.Invalid("A new course needs an id.");
        var title = request.Title?.Trim() is { Length: > 0 } named ? named : null;
        if (title?.Length > LongestTitle) throw AuthoringException.Invalid($"A title is at most {LongestTitle} characters.");

        var target = folders.Of(id);
        if (Directory.Exists(target)) throw AuthoringException.Conflict($"The course '{id}' is already being worked on.");
        // A new id must be free in the school too: trying the course would otherwise replace a course nobody meant.
        if (id != source?.Id && host.Courses().Any(c => c.Id == id)) throw AuthoringException.Conflict($"The id '{id}' is taken by a course that is installed. Choose another.");

        var work = folders.Work();
        try
        {
            var folder = Path.Combine(work, id);
            if (source is null) CourseTemplate.WriteTo(folder);
            else DraftCopy.Copy(source.Folder, folder);

            var manifest = ManifestFile.In(folder) ?? throw AuthoringException.Invalid("The course to start from has no manifest that can be read.");
            if (source is null || id != source.Id) Renamed(manifest, id, title ?? (source is null ? null : $"Copy of {source.Title}"), source, Author(request));
            else if (title is not null) manifest.Set("title", title).Save();

            Directory.Move(folder, target);
            history.Forget(id);
            // A course opened as it is has been published already, as the version it has: the next one is one above it.
            if (id == source?.Id) state.SetPublished(id, source.Version);
            else state.Forget(id);
            return id;
        }
        finally
        {
            Directory.Delete(work, recursive: true);
        }
    }

    private static string Author(StartDraftRequest request)
    {
        var author = request.Author?.Trim() ?? "";
        return author.Length <= LongestTitle ? author : throw AuthoringException.Invalid($"An author's name is at most {LongestTitle} characters.");
    }

    /// <summary>A course under a new id is a new course: version 1, not finished, and, when it is a copy, naming what it was copied from.</summary>
    private static void Renamed(ManifestFile manifest, string id, string? title, HostCourse? source, string author)
    {
        // The author is whoever starts it: what is copied is another's work, named in clonedFrom, and no longer theirs to answer for.
        manifest.Set("id", id).Set("version", 1).Set("unfinished", true).Set("author", author);
        if (title is not null) manifest.Set("title", title);
        if (source is not null)
        {
            manifest.Set("clonedFrom", new JsonObject { ["id"] = source.Id, ["version"] = source.Version });
            manifest.Set("format", Math.Max(manifest.Number("format") ?? 1, CourseFormat.ClonedFrom));
        }
        manifest.Save();
    }
}
