namespace PositiveRate.Courses;

/// <param name="Wrong">Why the folder can't be taken as it is: a file named as a line's audio that is not the kind its name says, or too large. Null when there is none.</param>
/// <param name="Strays">Files and folders that are no voice and name no line the course says, as paths within the voice folder. A school never plays them.</param>
/// <param name="Lines">Audio files of the course's lines, all voices together.</param>
/// <param name="Opus">How many of them are Opus files, which a school of a format before <see cref="CourseFormat.OpusAudio"/> does not play.</param>
public sealed record VoiceFolderCheck(string? Wrong, IReadOnlyList<string> Strays, int Lines = 0, int Opus = 0);

/// <summary>
/// Checks a course's voice folder, and carries a student's added voice from one version of a course to the next.
/// The folder holds one folder per voice (<see cref="CourseVoices"/>); a voice's folder holds one audio file per line (<see cref="LineAudio.Find"/>) and may hold its manifest.
/// The school does not need the check to be safe (it only ever opens a file named by a line it says): the check is for whoever
/// publishes a course, and for telling an author what will not be heard.
/// </summary>
public static class CourseVoiceFolder
{
    /// <param name="names">The names the course's lines' audio can have (<see cref="CourseLines.Names"/>).</param>
    public static VoiceFolderCheck Check(string courseFolder, IReadOnlySet<string> names)
    {
        var voice = Path.Combine(courseFolder, LineAudio.Folder);
        if (File.Exists(voice)) return new VoiceFolderCheck($"'{LineAudio.Folder}' is a file. It must be a folder with one folder for each voice.", []);
        if (!Directory.Exists(voice)) return new VoiceFolderCheck(null, []);

        var strays = new List<string>();
        var lines = 0;
        var opus = 0;
        foreach (var entry in Entries(voice))
        {
            if (entry is not DirectoryInfo one || !CourseVoices.IsId(one.Name) || one.LinkTarget is not null)
            {
                strays.Add(entry.Name);
                continue;
            }

            foreach (var inside in Entries(one.FullName))
            {
                var path = $"{one.Name}/{inside.Name}";
                if (inside is FileInfo { Name: CourseVoices.Manifest, LinkTarget: null }) continue;
                if (inside is not FileInfo { LinkTarget: null } file || !IsLine(file.Name, names))
                {
                    strays.Add(path);
                    continue;
                }

                if (file.Length > LineAudio.MaxBytes) return new VoiceFolderCheck($"{LineAudio.Folder}/{path} is larger than {LineAudio.MaxBytes / (1024 * 1024)} MB, the most the audio of one line may be.", strays);
                if (!LooksRight(file.FullName)) return new VoiceFolderCheck($"{LineAudio.Folder}/{path} is not {(IsOpus(file.Name) ? "an Opus file (Opus in Ogg)" : "an mp3 file")}.", strays);
                lines++;
                if (IsOpus(file.Name)) opus++;
            }
        }

        return new VoiceFolderCheck(null, strays, lines, opus);
    }

    /// <summary>
    /// Copies the voices of an earlier version of a course into the version that replaces it: in each voice, every line the new version
    /// still says and its own voice lacks. What the new version brings wins, and audio of lines it no longer says is left behind.
    /// </summary>
    /// <param name="names">The names the new version's lines' audio can have.</param>
    /// <returns>How many lines' audio was carried over.</returns>
    public static int CarryOver(string oldCourseFolder, string newCourseFolder, IReadOnlySet<string> names)
    {
        var carried = 0;
        foreach (var voice in CourseVoices.In(oldCourseFolder))
        {
            var from = new DirectoryInfo(CourseVoices.Folder(oldCourseFolder, voice.Id));
            var to = CourseVoices.Folder(newCourseFolder, voice.Id);
            // A line the new version's voice says in either kind of file is the new version's.
            var lines = from.EnumerateFiles()
                .Where(file => IsLine(file.Name, names) && file.LinkTarget is null && LineAudio.Find(to, Path.GetFileNameWithoutExtension(file.Name)) is null).ToList();
            if (lines.Count == 0) continue;

            Directory.CreateDirectory(to);
            foreach (var file in lines) file.CopyTo(Path.Combine(to, file.Name));
            // The voice's name for people goes with it, where the new version has none for that voice.
            var manifest = new FileInfo(Path.Combine(from.FullName, CourseVoices.Manifest));
            if (manifest.Exists && manifest.LinkTarget is null && !File.Exists(Path.Combine(to, CourseVoices.Manifest))) manifest.CopyTo(Path.Combine(to, CourseVoices.Manifest));
            carried += lines.Count;
        }

        return carried;
    }

    private static IEnumerable<FileSystemInfo> Entries(string folder) =>
        new DirectoryInfo(folder).EnumerateFileSystemInfos().Where(entry => !CourseJunk.Is(entry.Name)).OrderBy(entry => entry.Name, StringComparer.Ordinal);

    public static bool LooksRight(string file)
    {
        Span<byte> head = stackalloc byte[LineAudio.HeadLength];
        using var stream = File.OpenRead(file);
        return LineAudio.LooksRight(file, head[..stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false)]);
    }

    private static bool IsOpus(string fileName) => Path.GetExtension(fileName) == LineAudio.OpusExtension;

    private static bool IsLine(string fileName, IReadOnlySet<string> names) =>
        LineAudio.IsAudioFile(fileName) && names.Contains(Path.GetFileNameWithoutExtension(fileName));
}
