using System.IO.Compression;
using PositiveRate.Courses;

namespace PositiveRate.Server;

/// <summary>
/// A course as the student has it, without its recorded lines: they are almost all of its size and change no grade.
/// Whoever reads the report then flies the recording against the same exercise files, also when the course was changed by hand.
/// The pictures stay, because a course is refused without one it names.
/// </summary>
public static class ReportCourseFiles
{
    public static void Add(ZipArchive zip, CoursePackage course)
    {
        var root = new DirectoryInfo(course.Folder);
        foreach (var (file, name) in Files(root, $"{ReportArchive.CoursesFolder}/{course.Id}").OrderBy(f => f.Name, StringComparer.Ordinal))
            zip.CreateEntryFromFile(file.FullName, name, CompressionLevel.Optimal);
    }

    private static IEnumerable<(FileInfo File, string Name)> Files(DirectoryInfo folder, string within)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos())
        {
            if (CourseJunk.Is(entry.Name) || (entry.Attributes & FileAttributes.ReparsePoint) != 0 || entry.LinkTarget is not null) continue;

            var name = $"{within}/{entry.Name}";
            if (entry is DirectoryInfo sub) foreach (var inside in Files(sub, name)) yield return inside;
            else if (entry is FileInfo file && !LineAudio.IsAudioFile(file.Name)) yield return (file, name);
        }
    }
}
