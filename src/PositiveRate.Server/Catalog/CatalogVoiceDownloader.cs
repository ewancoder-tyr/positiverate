using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>
/// Takes one voice of an installed course from the catalog: a course comes with its default voice and a sample of the others.
/// The page names only the course and the voice; the address, size, and checksum are read from the catalog here, for the installed
/// version of the course. The archive is downloaded into a temporary file in the data folder, checked, and unpacked by the school's
/// rules for a voice (<see cref="VoiceArchive"/>) before anything is put into the course.
/// </summary>
public sealed class CatalogVoiceDownloader(
    CatalogAddress address, CatalogReader reader, CatalogHttp http, CourseLibrary library, CourseInstaller installer, CourseFolderGate gate, IConfiguration config) : IDisposable
{
    private readonly string _dataDir = Path.GetFullPath(config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required."));

    /// <summary>One download at a time.</summary>
    private readonly SemaphoreSlim _one = new(1, 1);

    public void Dispose() => _one.Dispose();

    /// <returns>How many lines the voice now says in the course.</returns>
    /// <exception cref="NotFoundException">The school has no catalog, no such course is installed, or the catalog has no such voice of it.</exception>
    /// <exception cref="CatalogException">The catalog could not be read, or did not send the archive it lists.</exception>
    /// <exception cref="InvalidRequestException">The catalog has the voice for another version of the course, or the archive is refused.</exception>
    /// <exception cref="ConflictException">Another voice is being downloaded, or the course's folder can't be written.</exception>
    public async Task<int> InstallAsync(string courseId, string voiceId, CancellationToken ct)
    {
        if (!address.IsSet || !CourseVoices.IsId(voiceId)) throw new NotFoundException();

        var course = library.Require(courseId);
        var reading = await reader.ReadAsync(fresh: false, ct);
        if (reading.Index is not { } index) throw new CatalogException(reading.Problem ?? "The catalog can't be read.");

        // A voice is the audio of one version's lines: only the installed version's own is taken.
        var entry = index.Courses.FirstOrDefault(c => c.Id == courseId && c.Version == course.Manifest.Version);
        if (entry?.Voices?.FirstOrDefault(v => v.Id == voiceId) is not { } voice)
        {
            throw index.Courses.Any(c => c.Id == courseId && c.Voices?.Any(v => v.Id == voiceId) == true)
                ? new InvalidRequestException($"The catalog has this voice for another version of {course.Manifest.Title} than the one installed (version {course.Manifest.Version}). Update the course, then download the voice.")
                : new NotFoundException();
        }

        if (voice.Size > VoiceArchive.MaxArchiveBytes) throw new InvalidRequestException($"The voice is larger than {VoiceArchive.MaxArchiveBytes / (1024 * 1024)} MB, the most a voice may be.");

        var from = address.Archive(voice.Url, $"the voice {voice.Label}");
        if (!await _one.WaitAsync(0, ct)) throw new ConflictException("A voice is being downloaded already. Wait for it to finish.");
        var work = Path.Combine(_dataDir, $"voice-{Guid.NewGuid():N}");
        try
        {
            Directory.CreateDirectory(_dataDir);
            await using var file = new FileStream(
                Path.Combine(_dataDir, $"download-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
            await http.DownloadAsync(from, voice.Size, file, ct);
            file.Position = 0;
            if (!string.Equals(Convert.ToHexStringLower(await SHA256.HashDataAsync(file, ct)), voice.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidRequestException("The downloaded voice is not the file the catalog lists: its checksum is another. Nothing was changed.");

            file.Position = 0;
            int lines;
            try
            {
                lines = VoiceArchive.Unpack(file, work, CourseLines.Names(course, EngineLines.All));
            }
            catch (InvalidDataException e)
            {
                throw new InvalidRequestException(e.Message);
            }

            // A course in a read-only folder is first copied to where the school writes.
            await installer.WritableAsync(courseId, ct);
            using var held = await gate.EnterAsync(ct);
            // Asked again inside the gate: the course may have been replaced while the voice came.
            var now = library.Require(courseId);
            if (now.Manifest.Version != course.Manifest.Version) throw new ConflictException("The course was replaced while its voice was downloaded. Download the voice again.");

            var folder = CourseVoices.Folder(now.Folder, voiceId);
            try
            {
                Directory.CreateDirectory(folder);
                foreach (var unpacked in Directory.GetFiles(work))
                {
                    var name = Path.GetFileName(unpacked);
                    if (name == CourseVoices.Manifest) File.Move(unpacked, Path.Combine(folder, name), true);
                    else CourseVoice.Put(folder, Path.GetFileNameWithoutExtension(name), partial => File.Move(unpacked, partial, true), Path.GetExtension(name));
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new ConflictException($"The voice could not be written into the course: {e.Message}");
            }

            return lines;
        }
        finally
        {
            if (Directory.Exists(work)) Directory.Delete(work, true);
            _one.Release();
        }
    }
}
