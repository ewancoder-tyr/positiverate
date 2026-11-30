namespace PositiveRate.Publishing;

/// <summary>
/// The first step of publishing: a course arrives as a folder or as an archive, and either way becomes a working folder
/// named by the course's id. An archive is unpacked as a school unpacks it; a folder is copied, so the author's files are never changed.
/// Both are held to the same limits, and nothing here reads the course.
/// </summary>
public static class CourseIntake
{
    /// <param name="source">A course folder or a course archive.</param>
    /// <param name="into">A folder that is new or empty. The course's own folder is made inside it.</param>
    /// <returns>The working folder of the course, or why it is refused.</returns>
    public static UnpackedCourse Take(string source, string into, ArchiveLimits limits)
    {
        if (File.Exists(source)) return CourseArchive.Unpack(source, into, limits);
        if (!Directory.Exists(source)) return Refused($"There is no course folder or archive at '{source}'.");

        var id = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetFullPath(source)));
        if (!CourseIds.IsPlain(id)) return Refused($"The folder '{id}' is not named by a course id: it {CourseIds.Rule}.");
        if (CourseLinks.First(source) is { } link) return Refused($"'{link}' is a link. A course holds only plain files and folders.");

        try
        {
            var folder = Path.Combine(into, id);
            return new Copy(limits).Problem(new DirectoryInfo(source), folder) is { } problem ? Refused(problem) : new UnpackedCourse(folder, null);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return Refused($"The course's folder can't be copied: {e.Message}");
        }
    }

    private static UnpackedCourse Refused(string problem) => new(null, problem);

    /// <summary>One copy of a folder, counting what it has copied against the limits.</summary>
    private sealed class Copy(ArchiveLimits limits)
    {
        private int _entries;
        private long _bytes;

        /// <summary>Copies a folder and everything in it. Returns why it stopped, or null when all of it was copied.</summary>
        public string? Problem(DirectoryInfo from, string to)
        {
            Directory.CreateDirectory(to);
            foreach (var entry in from.EnumerateFileSystemInfos().OrderBy(e => e.Name, StringComparer.Ordinal))
            {
                if (++_entries > limits.Entries) return $"The course holds more than {limits.Entries} files.";

                var target = Path.Combine(to, entry.Name);
                if (entry is DirectoryInfo sub)
                {
                    if (Problem(sub, target) is { } inside) return inside;
                    continue;
                }

                var size = ((FileInfo)entry).Length;
                if (size > limits.FileBytes) return $"'{entry.Name}' is larger than {Megabytes(limits.FileBytes)}.";
                if ((_bytes += size) > limits.UnpackedBytes) return $"The course is larger than {Megabytes(limits.UnpackedBytes)}.";
                File.Copy(entry.FullName, target);
            }

            return null;
        }

        private static string Megabytes(long bytes) => $"{bytes / (1024 * 1024)} MB";
    }
}
