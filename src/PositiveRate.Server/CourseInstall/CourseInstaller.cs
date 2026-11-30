using System.Security.Cryptography;

namespace PositiveRate.Server;

/// <summary>A folder of the same id as a course about to be installed, already in one of the school's course folders. Version and Title are null when the school could not read it.</summary>
public sealed record ExistingCourse(string Place, int? Version, string? Title);

/// <summary>
/// What became of an archive handed to the school. Course is what the archive's course says about itself. Installed is false when a course
/// of that id is already there and nobody said to replace it: nothing was changed, and Existing says what is there, to ask about.
/// </summary>
/// <param name="VoiceKept">
/// How many lines' audio was carried over from the replaced course's voice folder: the lines the new version still says and
/// brings no voice for.
/// </param>
public sealed record CourseInstallResult(CourseManifest Course, bool Installed, ExistingCourse? Existing = null, int VoiceKept = 0);

/// <summary>
/// Adds, replaces, and removes the courses of a running school, and has the school read its course folders again.
/// A course arrives as one archive (<see cref="CourseArchive"/>) and nothing of it is trusted: it is checked against the expected
/// checksum before it is opened, unpacked in a working folder beside the courses, read as the school reads any course, and moved
/// into place only when accepted. A refused one leaves nothing behind. Every course is the same here: any can be replaced or removed.
/// A replaced or removed folder is moved aside, never deleted on the spot (<see cref="RemovedCourses"/>), and a replacement keeps
/// the voice that was added to the earlier version (<see cref="CourseVoiceFolder.CarryOver"/>).
/// A read-only course folder (<see cref="CourseLibrary.MainReadOnly"/>) is never written: a course of it is replaced by a copy in the
/// writable folder, which stands in for it; removing one hides it (<see cref="HiddenCourses"/>); and before its voice is written it
/// is copied there whole (<see cref="WritableAsync"/>).
/// Nothing changes while an exercise is being recorded.
/// </summary>
public sealed class CourseInstaller(CourseLibrary library, LiveFlights live, StudentService student, TimeProvider time, CourseFolderGate gate)
{
    /// <summary>The working folder of an install, inside a course folder. The library reads no folder that begins with a dot.</summary>
    private const string Incoming = ".incoming";

    /// <summary>How the file of an upload that waits for its turn begins. No folder is made for them, so an install leaves nothing behind.</summary>
    private const string UploadPrefix = ".upload-";
    private static readonly TimeSpan LeftBehindAfter = TimeSpan.FromDays(1);

    /// <summary>
    /// A new course goes into the folder for new courses (the additional folder when one is set, otherwise the main one).
    /// A course whose id is already in one of the folders takes that one's place, whole, and only when <paramref name="replace"/> says so.
    /// </summary>
    /// <param name="archive">Read once, to the end or to the size limit.</param>
    /// <param name="sha256">The SHA-256 the archive must have, in hex. Null or empty when none was given. Checked before anything is unpacked.</param>
    /// <param name="replace">Without it an archive of a course that is already there changes nothing and the answer says what is there.</param>
    /// <param name="expectedId">The course the archive was offered as. An archive that holds another course is refused, so it can't replace a course nobody named.</param>
    /// <param name="nothingToLose">
    /// Asked about the folder of the course that is about to be replaced: when it says yes, that folder is not kept aside (<see cref="RemovedCourses"/>)
    /// but let go. Only for a caller that knows the folder to be a copy of something it still has: the constructor's own earlier trial of the same course.
    /// </param>
    /// <exception cref="InvalidRequestException">The archive or the course in it is refused. The message says why.</exception>
    /// <exception cref="ConflictException">An exercise is being recorded, or the course's files are in use.</exception>
    public async Task<CourseInstallResult> InstallAsync(Stream archive, string? sha256, bool replace, CancellationToken ct, string? expectedId = null, Func<string, bool>? nothingToLose = null)
    {
        RequireNoRecording();
        var writable = RequireWritable();
        // Received before the gate is taken: a slow upload must not hold up every other change to the courses.
        var upload = await ReceiveAsync(archive, writable, ct);
        try
        {
            using var held = await gate.EnterAsync(ct);
            return Install(upload, writable, sha256, replace, expectedId, nothingToLose);
        }
        finally
        {
            TryDeleteFile(upload.File);
        }
    }

    private CourseInstallResult Install((string File, string Hash) upload, string writable, string? sha256, bool replace, string? expectedId, Func<string, bool>? nothingToLose)
    {
        RequireNoRecording();
        // The archive is kept where new courses go; the course is unpacked beside the place it will take, so moving it there stays on one volume.
        var staging = Work(writable);
        var work = staging;
        try
        {
            InFiles(() => Fresh(staging));
            var file = Path.Combine(staging, "archive.zip");
            InFiles(() => File.Move(upload.File, file));
            var hash = upload.Hash;
            if (sha256 is { Length: > 0 } && !string.Equals(hash, sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidRequestException("The file is not the one that was offered: its checksum is different. Nothing was installed.");

            // Only to choose where to unpack: what the archive really holds is decided by unpacking it.
            var place = CourseArchive.CourseId(file) is { } named ? PlaceFor(named) : library.NewCoursesPlace;
            var root = library.FolderOf(place)!;
            if (Work(root) != staging)
            {
                work = Work(root);
                InFiles(() => Fresh(work));
            }

            var unpacked = CourseArchive.Unpack(file, Path.Combine(work, "unpacked"));
            if (unpacked.Folder is not { } folder) throw new InvalidRequestException(unpacked.Problem!);

            var id = Path.GetFileName(folder);
            if (expectedId is not null && id != expectedId) throw new InvalidRequestException($"The file holds the course '{id}', not '{expectedId}', which it was offered as. Nothing was installed.");
            var read = CourseReader.Read(folder);
            if (read.Course is not { } course) throw new InvalidRequestException($"The course '{id}' is refused: {read.Refused!.Problem}");

            var target = Path.Combine(root, id);
            // A course of that id in a read-only folder is there too, though this one would go beside it: it is replaced all the same.
            var there = Directory.Exists(target) ? place : library.PlaceOf(id);
            if (there is not null && !replace) return new CourseInstallResult(course.Manifest, false, Existing(id, there));

            RequireNoRecording();
            var voiceKept = 0;
            var touched = false;
            try
            {
                InFiles(() =>
                {
                    touched = true;
                    // The earlier version goes whole, so none of its files lingers in the new one. It is kept aside, not deleted.
                    var earlier = !Directory.Exists(target) ? null
                        : nothingToLose?.Invoke(target) == true ? LetGo(target, Path.Combine(work, "replaced"))
                        : RemovedCourses.Keep(target, VersionAt(id, place), time.GetLocalNow());
                    Directory.Move(folder, target);
                    // Except the voice somebody added to it: what the new version still says and brings no voice of its own for keeps its sound.
                    if (earlier is not null) voiceKept = CourseVoiceFolder.CarryOver(earlier, target, CourseLines.Names(course, EngineLines.All));
                    // A course of that id that was removed from a read-only folder is installed again: it is taught again when this copy goes.
                    HiddenCourses.Show(writable, id);
                });
            }
            finally
            {
                // Also when a step failed half way: the library must not go on serving a folder that was moved away.
                if (touched) Changed();
            }

            return new CourseInstallResult(course.Manifest, true, VoiceKept: voiceKept);
        }
        finally
        {
            TryDelete(staging);
            TryDelete(work);
        }
    }

    /// <summary>
    /// Removes a course, or a course folder the school refused, from the folder it lies in. The student's recordings and progress in it stay,
    /// and the folder itself is kept aside for a while (<see cref="RemovedCourses"/>). One in a read-only folder can't be moved, so it is hidden
    /// instead (<see cref="HiddenCourses"/>). A course whose copy stands in for one of the read-only folder goes whole: the copy is moved aside,
    /// and the one it stood in for is hidden, so Remove never brings back an earlier version.
    /// </summary>
    /// <param name="place">Which course folder to remove it from (<see cref="CoursePlaces"/>). Needed only when both hold a folder of that name and the school writes both.</param>
    /// <exception cref="NotFoundException">No course folder of that name is there.</exception>
    /// <exception cref="InvalidRequestException">Both course folders hold one, the school writes both, and none was named.</exception>
    /// <exception cref="ConflictException">The folder holds no manifest, the school can write no folder to hide it in, an exercise is being recorded, or the course's files are in use.</exception>
    public void Remove(string courseId, string? place = null)
    {
        if (courseId.Length == 0 || courseId[0] == '.' || Path.GetFileName(courseId) != courseId || CourseJunk.Is(courseId)) throw new NotFoundException();

        var found = PlacesOf(courseId);
        if (place is null ? found.Count == 0 : !found.Contains(place)) throw new NotFoundException();
        var chosen = place is null ? found : [place];
        // The copy being taught goes with the one of the read-only folder it stands in for, wherever it was named: Remove never brings back an earlier version.
        if (place is not null && library.PlaceOf(courseId) == place && library.Covered(courseId) is { } under && found.Contains(under.Place)) chosen = [place, under.Place];
        var moved = chosen.Where(library.IsWritable).ToList();
        var hidden = chosen.Where(p => !library.IsWritable(p)).ToList();
        if (moved.Count > 1) throw new InvalidRequestException($"'{courseId}' is in both course folders. Say which copy to remove.");

        foreach (var from in moved)
        {
            // The additional folder can be any folder on the computer. Only what says it is a course is ever deleted from it.
            if (!File.Exists(Path.Combine(library.FolderOf(from)!, courseId, CoursePackage.ManifestFile)))
                throw new ConflictException($"The folder '{courseId}' has no {CoursePackage.ManifestFile}, so the school does not take it for a course and will not delete it. Delete it by hand.");
        }

        var writable = hidden.Count > 0 ? RequireWritable() : null;
        RequireNoRecording();
        using var held = gate.Enter();
        InFiles(() =>
        {
            // Moved, never deleted file by file: the course is there whole or not at all, and a wrong press can be undone by hand.
            foreach (var from in moved) RemovedCourses.Keep(Path.Combine(library.FolderOf(from)!, courseId), VersionAt(courseId, from), time.GetLocalNow());
            if (writable is not null) HiddenCourses.Hide(writable, courseId);
        });
        Changed();
    }

    /// <summary>Shows again a course of the read-only folder that was removed (<see cref="HiddenCourses"/>).</summary>
    /// <exception cref="NotFoundException">No course of that name is hidden.</exception>
    /// <exception cref="ConflictException">An exercise is being recorded, or the list of hidden courses could not be written.</exception>
    public void Show(string courseId)
    {
        if (library.Hidden.All(course => course.Id != courseId)) throw new NotFoundException();

        var writable = RequireWritable();
        RequireNoRecording();
        using var held = gate.Enter();
        InFiles(() => HiddenCourses.Show(writable, courseId));
        Changed();
    }

    /// <summary>
    /// The course as one the school may write into, for its voice. A course of a read-only folder is first copied whole into the folder the
    /// school writes, where the copy stands in for it from then on (<see cref="CourseLibrary.Covered"/>); any other is given back as it is.
    /// Called before the caller holds the <see cref="CourseFolderGate"/>, which a copy takes.
    /// </summary>
    /// <exception cref="NotFoundException">No such course is installed.</exception>
    /// <exception cref="ConflictException">A copy is needed and an exercise is being recorded, the school can write no folder, or the files can't be copied.</exception>
    public async Task<CoursePackage> WritableAsync(string courseId, CancellationToken ct)
    {
        if (IsWritten(courseId)) return library.Require(courseId);

        // The copy is a course the library reads in place of the other, which it never does while a recording holds its exercise.
        if (live.AnyRecording) throw new ConflictException("End the exercise in progress first. This course is in a read-only folder, so it is copied into your courses folder before its voice changes.");
        var root = RequireWritable();
        using var held = await gate.EnterAsync(ct);
        if (IsWritten(courseId)) return library.Require(courseId);

        var course = library.Require(courseId);
        var target = Path.Combine(root, courseId);
        if (Directory.Exists(target)) throw new ConflictException($"A folder named '{courseId}' is in '{root}' already, and the school could not read it. Remove it first.");

        var work = Work(root);
        try
        {
            InFiles(() =>
            {
                Fresh(work);
                var copy = Path.Combine(work, courseId);
                CopyFolder(course.Folder, copy);
                Directory.Move(copy, target);
            });
        }
        finally
        {
            TryDelete(work);
        }

        Changed();
        return library.Require(courseId);
    }

    /// <summary>Whether the course being taught lies in a folder the school writes.</summary>
    /// <exception cref="NotFoundException">No such course is installed.</exception>
    private bool IsWritten(string courseId) =>
        library.PlaceOf(courseId) is { } place ? library.IsWritable(place) : throw new NotFoundException();

    /// <exception cref="ConflictException">It can write none.</exception>
    private string RequireWritable() => library.WritableFolder ?? throw new ConflictException(
        "The school can't write to any courses folder: its main folder is read-only, and no additional folder is set (Courses:ExtraDir).");

    /// <summary>Copies a course folder whole, passing over what a system leaves behind and never following a link.</summary>
    private static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var entry in new DirectoryInfo(from).EnumerateFileSystemInfos())
        {
            if (entry.LinkTarget is not null || CourseJunk.Is(entry.Name)) continue;
            if (entry is DirectoryInfo folder) CopyFolder(folder.FullName, Path.Combine(to, entry.Name));
            else ((FileInfo)entry).CopyTo(Path.Combine(to, entry.Name));
        }
    }

    /// <summary>Reads the course folders again, for a course put there or taken away by hand.</summary>
    /// <exception cref="ConflictException">An exercise is being recorded.</exception>
    public void Rescan()
    {
        RequireNoRecording();
        using var held = gate.Enter();
        Changed();
    }

    private void Changed()
    {
        library.Reload();
        student.CoursesChanged();
    }

    /// <summary>The course folders that hold a folder of this name now, read by the school or not, apart from one that is hidden.</summary>
    private List<string> PlacesOf(string courseId) =>
    [
        .. library.Folders
            .Where(folder => Directory.Exists(Path.Combine(folder.Path, courseId)) && !library.Hidden.Any(h => h.Id == courseId && h.Place == folder.Place))
            .Select(folder => folder.Place),
    ];

    /// <summary>
    /// Where a course of this id is installed: in the place of the folder of that name when the school writes it, otherwise where new courses go.
    /// A copy in a read-only folder is never replaced in place: the new one goes beside it, in the folder the school writes, and stands in for it.
    /// </summary>
    /// <exception cref="InvalidRequestException">Both course folders hold one: which is to be replaced is not the school's to choose.</exception>
    private string PlaceFor(string courseId) => PlacesOf(courseId).Where(library.IsWritable).ToList() switch
    {
        [] => library.NewCoursesPlace,
        [var only] => only,
        _ => throw new InvalidRequestException($"The course '{courseId}' is installed twice, once in each course folder. Remove one copy first, then add this one again."),
    };

    private ExistingCourse Existing(string courseId, string place) =>
        library.PlaceOf(courseId) == place && library.Find(courseId) is { } taught
            ? new ExistingCourse(place, taught.Manifest.Version, taught.Manifest.Title)
            : new ExistingCourse(place, null, null);

    /// <summary>The version of the copy of a course that lies in one of the folders. Null for a folder the school could not read.</summary>
    private int? VersionAt(string courseId, string place) =>
        library.PlaceOf(courseId) == place ? library.Find(courseId)?.Manifest.Version
        : library.Duplicate(courseId) is { } other && other.Place == place ? other.Version
        : null;

    private static string Work(string root) => Path.Combine(root, Incoming);

    public void RequireNoRecording()
    {
        if (live.AnyRecording) throw new ConflictException("End the exercise in progress before changing the courses.");
    }

    /// <summary>Saves an upload under a name of its own, so that several can arrive at once. A file a stopped school left behind is swept here.</summary>
    private static async Task<(string File, string Hash)> ReceiveAsync(Stream archive, string root, CancellationToken ct)
    {
        var file = Path.Combine(root, $"{UploadPrefix}{Guid.NewGuid():N}.zip");
        var saved = false;
        try
        {
            Directory.CreateDirectory(root);
            foreach (var left in new DirectoryInfo(root).EnumerateFiles(UploadPrefix + "*").Where(f => f.LastWriteTimeUtc < DateTime.UtcNow - LeftBehindAfter)) TryDeleteFile(left.FullName);
            var hash = await SaveAsync(archive, file, ct);
            saved = true;
            return (file, hash);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConflictException($"The course's files couldn't be changed: {e.Message}");
        }
        finally
        {
            if (!saved) TryDeleteFile(file);
        }
    }

    /// <summary>Writes the archive to a file, no further than the size limit, and gives its SHA-256 in hex.</summary>
    private static async Task<string> SaveAsync(Stream archive, string file, CancellationToken ct)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        await using var to = new FileStream(file, FileMode.CreateNew, FileAccess.Write);
        var buffer = new byte[81920];
        long size = 0;
        int read;
        while ((read = await archive.ReadAsync(buffer, ct)) > 0)
        {
            size += read;
            if (size > CourseArchive.MaxArchiveBytes) throw new InvalidRequestException($"The file is larger than {CourseArchive.MaxArchiveBytes / (1024 * 1024)} MB, the most a course may be.");
            hash.AppendData(buffer, 0, read);
            await to.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private static void InFiles(Action change)
    {
        try
        {
            change();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new ConflictException($"The course's files couldn't be changed: {e.Message}");
        }
    }

    /// <summary>An empty working folder, with the course folder around it made when it is not there yet.</summary>
    private static void Fresh(string work)
    {
        Delete(work);
        Directory.CreateDirectory(work);
    }

    private static void Delete(string folder)
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    /// <summary>Moves a folder that is not kept into the install's working folder, which is deleted when the install ends.</summary>
    private static string LetGo(string folder, string into)
    {
        Directory.Move(folder, into);
        return into;
    }

    /// <summary>What is left of a finished install is deleted now, or by the next one.</summary>
    private static void TryDeleteFile(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    private static void TryDelete(string folder)
    {
        try
        {
            Delete(folder);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }
}
