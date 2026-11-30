using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

public sealed record ExportedCourse(Stream Archive, string FileName);

/// <summary>
/// Gives any course of the school as one archive, in the form "Add a course" takes (<see cref="CourseArchiveWriter"/>, which the
/// publisher also writes with): that is how a course is shared. The archive is written whole to a temporary file in the data folder
/// first, so a course that can't be packed is an error and never half a download. Exporting changes nothing, so it is allowed while
/// an exercise is being recorded.
/// </summary>
public sealed class CourseExporter(CourseLibrary library, IConfiguration config, TimeProvider time)
{
    private readonly string _dataDir = Path.GetFullPath(config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required."));

    /// <param name="place">Which copy, when the course is in both course folders (<see cref="CoursePlaces"/>). Left out, the one being taught.</param>
    /// <exception cref="NotFoundException">No such course is installed, or not in that folder.</exception>
    /// <exception cref="ConflictException">The course's files could not be read.</exception>
    public ExportedCourse Export(string courseId, string? place = null)
    {
        var (folder, version) = Copy(courseId, place);
        Directory.CreateDirectory(_dataDir);
        var file = new FileStream(Path.Combine(_dataDir, $"export-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
        try
        {
            CourseArchiveWriter.Write(folder, file, time.GetLocalNow());
            file.Position = 0;
            return new ExportedCourse(file, $"{courseId}-{version}.zip");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            file.Dispose();
            throw new ConflictException($"The course's files couldn't be read: {e.Message}");
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>The folder and the version of the copy asked for: the course being taught, or its second copy in the other folder.</summary>
    private (string Folder, int Version) Copy(string courseId, string? place)
    {
        var taught = library.Require(courseId);
        if (place is null || place == library.PlaceOf(courseId)) return (taught.Folder, taught.Manifest.Version);
        if (library.Duplicate(courseId) is { } other && other.Place == place) return (Path.Combine(library.FolderOf(place)!, courseId), other.Version);
        throw new NotFoundException();
    }
}
