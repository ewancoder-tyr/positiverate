namespace PositiveRate.Authoring;

/// <summary>The title and the version are the manifest's, as far as it can be read.</summary>
public sealed record DraftSummary(string Id, string Title, int? Version, bool Unfinished);

/// <summary>One course being worked on, with what a school would say of it.</summary>
/// <param name="Problem">Why a school would refuse the course as it stands, in the reader's own words. Null when a school takes it.</param>
/// <param name="Stages">Null, with the lessons and exercises, while the course is refused.</param>
/// <param name="InSchool">The version of the course of the same id in the host's school. Null when the school has none.</param>
/// <param name="InSchoolTrial">What the school has is a trial of this course, not a published version.</param>
/// <param name="Published">The version last published from here. Null when it was never published.</param>
/// <param name="NextVersion">The version publishing would give now.</param>
/// <param name="Undo">The path of the file whose last change an undo would take back. Null when there is nothing to undo.</param>
/// <param name="Redo">The path of the file a redo would change again. Null when there is nothing to redo.</param>
public sealed record DraftDetail(string Id, string Title, int? Version, bool Unfinished, string? Problem, int? Stages, int? Lessons, int? Exercises, CourseOrigin? ClonedFrom, int? InSchool, int? Published, int NextVersion, string? Undo, string? Redo, bool InSchoolTrial = false);

public sealed class Drafts(DraftFolders folders, IAuthoringHost host, DraftState state, DraftHistory history)
{
    public IReadOnlyList<DraftSummary> All() => [.. folders.Ids().Select(id => Summary(id, ManifestFile.In(folders.Of(id))))];

    /// <exception cref="AuthoringException">No course of that id is being worked on.</exception>
    public DraftDetail Get(string id)
    {
        var folder = folders.Existing(id);
        var summary = Summary(id, ManifestFile.In(folder));
        // The school's own reader, so "it reads" here means a school takes it.
        var read = CourseReader.Read(folder);
        var course = read.Course;
        var installed = host.Courses().FirstOrDefault(c => c.Id == id);
        return new DraftDetail(id, summary.Title, summary.Version, summary.Unfinished, read.Refused?.Problem,
            course?.Curriculum.Course.Stages.Count, course?.Curriculum.Lessons.Count, course?.All.Count(e => e.AlternativeOf is null),
            course?.Manifest.ClonedFrom ?? ManifestFile.In(folder)?.ClonedFrom, installed?.Version, state.Published(id), state.NextVersion(id, summary.Version), history.ToUndo(id)?.Path, history.ToRedo(id)?.Path, installed?.Trial ?? false);
    }

    /// <summary>A course of the same id in the school is not touched.</summary>
    /// <exception cref="AuthoringException">No course of that id is being worked on.</exception>
    public void Delete(string id)
    {
        Directory.Delete(folders.Existing(id), recursive: true);
        state.Forget(id);
        history.Forget(id);
    }

    private static DraftSummary Summary(string id, ManifestFile? manifest) =>
        new(id, manifest?.Text("title") is { Length: > 0 } title ? title : id, manifest?.Number("version"), manifest?.Flag("unfinished") ?? false);
}
