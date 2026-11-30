using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>
/// Takes a course from the catalog into the school: the server downloads it, never the browser. The page names only the course;
/// the version, address, and checksum are read from the catalog's index here. The archive is downloaded whole into a temporary file
/// in the data folder, then handed to <see cref="CourseInstaller"/> with the index's checksum, as a file the student chose would be.
/// A download that fails leaves nothing behind.
/// </summary>
public sealed class CatalogDownloader(CatalogAddress address, CatalogReader reader, CatalogHttp http, CourseLibrary library, CourseInstaller installer, IConfiguration config) : IDisposable
{
    private readonly string _dataDir = Path.GetFullPath(config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required."));

    /// <summary>One download at a time.</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);

    public void Dispose() => _gate.Dispose();

    /// <summary>
    /// Installs the version this school is offered. An installed course is replaced only by a later version,
    /// which is what Update on the page asks for.
    /// </summary>
    /// <exception cref="NotFoundException">The school has no catalog, or the catalog has no such course.</exception>
    /// <exception cref="CatalogException">The catalog could not be read, or did not send the archive it lists.</exception>
    /// <exception cref="InvalidRequestException">There is nothing to install, or the archive or the course in it is refused.</exception>
    /// <exception cref="ConflictException">An exercise is being recorded, or another download is running.</exception>
    public async Task<CourseInstallResult> InstallAsync(string courseId, CancellationToken ct)
    {
        if (!address.IsSet) throw new NotFoundException();

        var reading = await reader.ReadAsync(fresh: false, ct);
        if (reading.Index?.Finished() is not { } index) throw new CatalogException(reading.Problem ?? "The catalog can't be read.");

        if (index.Offer(CourseFormat.Current).FirstOrDefault(c => c.Id == courseId) is not { } entry)
        {
            throw index.Latest(courseId) is { } later
                ? new InvalidRequestException($"{later.Title} is written for a newer school than this one. Update the school, then download it.")
                : new NotFoundException();
        }

        var installed = library.Find(courseId);
        if (installed is not null && library.Duplicate(courseId) is not null)
            throw new InvalidRequestException($"{entry.Title} is installed twice, once in each course folder. Remove one copy first, then update it.");
        if (installed is not null && installed.Manifest.Version >= entry.Version)
            throw new InvalidRequestException($"{entry.Title} version {installed.Manifest.Version} is installed, and the catalog has nothing newer.");
        if (entry.Size > CourseArchive.MaxArchiveBytes)
            throw new InvalidRequestException($"{entry.Title} is larger than {CourseArchive.MaxArchiveBytes / (1024 * 1024)} MB, the most a course may be.");

        var from = address.Archive(entry);
        installer.RequireNoRecording();
        if (!await _gate.WaitAsync(0, ct)) throw new ConflictException("A course is being downloaded already. Wait for it to finish.");
        try
        {
            Directory.CreateDirectory(_dataDir);
            await using var file = new FileStream(
                Path.Combine(_dataDir, $"download-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
            await http.DownloadAsync(from, entry.Size, file, ct);
            file.Position = 0;

            var result = await installer.InstallAsync(file, entry.Sha256, replace: installed is not null, ct, expectedId: courseId);
            if (!result.Installed)
                throw new InvalidRequestException($"A folder named '{courseId}' is already among the courses, and the school could not read it. Remove it under \"Could not be read\", then download the course again.");
            return result;
        }
        finally
        {
            _gate.Release();
        }
    }
}
