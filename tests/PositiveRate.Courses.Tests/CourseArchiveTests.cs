using System.IO.Compression;
using Xunit;

namespace PositiveRate.Courses.Tests;

/// <summary>A course archive comes from someone else: it is unpacked only where it was told to, only as plain files, and only up to the limits.</summary>
public sealed class CourseArchiveTests : IDisposable
{
    private const int UnixLink = 0xA1FF;
    private const int UnixPipe = 0x11B6;
    private static readonly ArchiveLimits Small = new(ArchiveBytes: 100_000, UnpackedBytes: 50_000, FileBytes: 20_000, Entries: 10);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-archive-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private string Into => Path.Combine(_root, "into");

    /// <summary>A zip with the entries given: a name, its content, and the Unix file type it claims (0 for none).</summary>
    private static MemoryStream Zip(params (string Name, byte[] Content, int Mode)[] entries)
    {
        var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, content, mode) in entries)
            {
                var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                if (mode != 0) entry.ExternalAttributes = mode << 16;
                using var to = entry.Open();
                to.Write(content);
            }
        }

        stream.Position = 0;
        return stream;
    }

    private static (string, byte[], int) Text(string name, string text = "{}", int mode = 0) => (name, System.Text.Encoding.UTF8.GetBytes(text), mode);

    /// <summary>Everything under the test's folder, to see that a refused archive wrote nothing outside the folder it was given.</summary>
    private string[] Outside() =>
        Directory.Exists(_root) ? [.. Directory.GetFileSystemEntries(_root, "*", SearchOption.AllDirectories).Where(path => !path.StartsWith(Into, StringComparison.Ordinal))] : [];

    [Fact]
    public void A_zipped_course_folder_is_unpacked_and_read_as_the_course()
    {
        var file = Path.Combine(_root, "course.zip");
        Directory.CreateDirectory(_root);
        ZipFile.CreateFromDirectory(Checkout.ExtremeFolder, file, CompressionLevel.Optimal, includeBaseDirectory: true);

        var unpacked = CourseArchive.Unpack(file, Into);

        Assert.Null(unpacked.Problem);
        Assert.Equal(Path.Combine(Into, Checkout.Extreme), unpacked.Folder);
        var read = CourseReader.Read(unpacked.Folder!);
        Assert.Null(read.Refused);
        Assert.Equal(Checkout.ExtremeCourse.Curriculum.Lessons.Count, read.Course!.Curriculum.Lessons.Count);
    }

    [Fact]
    public void Folder_entries_and_unix_file_types_of_plain_files_are_taken()
    {
        using var zip = Zip(("tiny/", [], 0x41ED), Text("tiny/manifest.json", "{}", 0x81A4), ("tiny/lessons/", [], 0), Text("tiny/lessons/a.json"));

        var unpacked = CourseArchive.Unpack(zip, Into);

        Assert.Null(unpacked.Problem);
        Assert.True(File.Exists(Path.Combine(Into, "tiny", "lessons", "a.json")));
    }

    public static TheoryData<string, string> Escapes => new()
    {
        { "../evil.json", "leaves the course's folder" },
        { "tiny/../../evil.json", "leaves the course's folder" },
        { "tiny/lessons/../../../evil.json", "leaves the course's folder" },
        { "/evil.json", "absolute path" },
        { "/tmp/evil.json", "absolute path" },
        { "C:/evil.json", "colon" },
        // A backslash is read as a slash, and the name is then refused for what it is.
        { "C:\\evil.json", "colon" },
        { "tiny\\..\\..\\evil.json", "leaves the course's folder" },
        { "..\\evil.json", "leaves the course's folder" },
        { "\\evil.json", "absolute path" },
        { "\\\\server\\share\\evil.json", "absolute path" },
        { "tiny\\lessons/..\\../..\\evil.json", "leaves the course's folder" },
        { "tiny//evil.json", "empty name" },
        { "tiny/./evil.json", "leaves the course's folder" },
        { "tiny/ev\nil.json", "control character" },
        { "tiny/" + new string('a', 250) + ".json", "longer than" },
    };

    [Theory]
    [MemberData(nameof(Escapes))]
    public void An_entry_that_would_leave_the_folder_is_refused_and_nothing_is_written_outside(string name, string reason)
    {
        using var zip = Zip(Text("tiny/manifest.json"), Text(name, "evil"));

        var unpacked = CourseArchive.Unpack(zip, Into);

        Assert.Null(unpacked.Folder);
        Assert.Contains(reason, unpacked.Problem, StringComparison.Ordinal);
        Assert.Empty(Outside());
        Assert.False(File.Exists(Path.Combine(Path.GetTempPath(), "evil.json")));
    }

    [Theory]
    [InlineData(UnixLink)]
    [InlineData(UnixPipe)]
    public void A_link_or_a_special_file_is_refused(int mode)
    {
        using var zip = Zip(Text("tiny/manifest.json"), Text("tiny/images/passwd.png", "/etc/passwd", mode));

        var unpacked = CourseArchive.Unpack(zip, Into);

        Assert.Contains("link or a special file", unpacked.Problem, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(Into, "tiny", "images", "passwd.png")));
    }

    [Fact]
    public void An_archive_must_hold_one_folder_named_as_a_course_id()
    {
        using (var loose = Zip(Text("manifest.json"))) Assert.Contains("one folder", CourseArchive.Unpack(loose, Path.Combine(_root, "a")).Problem, StringComparison.Ordinal);
        using (var two = Zip(Text("one/manifest.json"), Text("two/manifest.json"))) Assert.Contains("one folder", CourseArchive.Unpack(two, Path.Combine(_root, "b")).Problem, StringComparison.Ordinal);
        using (var shouting = Zip(Text("Not An Id/manifest.json"))) Assert.Contains("not a course id", CourseArchive.Unpack(shouting, Path.Combine(_root, "c")).Problem, StringComparison.Ordinal);
        using (var hidden = Zip(Text(".incoming/manifest.json"))) Assert.Contains("not a course id", CourseArchive.Unpack(hidden, Path.Combine(_root, "d")).Problem, StringComparison.Ordinal);
        using (var empty = Zip()) Assert.Contains("empty", CourseArchive.Unpack(empty, Path.Combine(_root, "e")).Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void The_same_file_twice_also_in_another_case_is_refused()
    {
        using (var twice = Zip(Text("tiny/manifest.json"), Text("tiny/manifest.json"))) Assert.Contains("twice", CourseArchive.Unpack(twice, Path.Combine(_root, "a")).Problem, StringComparison.Ordinal);
        using (var cased = Zip(Text("tiny/manifest.json"), Text("tiny/Manifest.JSON"))) Assert.Contains("twice", CourseArchive.Unpack(cased, Path.Combine(_root, "b")).Problem, StringComparison.Ordinal);
        // A file where the archive already put a folder replaces nothing.
        using var clash = Zip(Text("tiny/lessons/a.json"), Text("tiny/lessons"));
        Assert.Null(CourseArchive.Unpack(clash, Path.Combine(_root, "c")).Folder);
    }

    [Fact]
    public void What_is_not_a_zip_is_refused_and_so_is_a_folder_that_is_not_empty()
    {
        using var text = new MemoryStream("not a zip at all"u8.ToArray());
        Assert.Contains("isn't a zip archive", CourseArchive.Unpack(text, Path.Combine(_root, "a")).Problem, StringComparison.Ordinal);

        var whole = Zip(Text("tiny/manifest.json", new string('x', 5000))).ToArray();
        using var cut = new MemoryStream(whole[..(whole.Length / 2)]);
        Assert.Contains("isn't a zip archive", CourseArchive.Unpack(cut, Path.Combine(_root, "b")).Problem, StringComparison.Ordinal);

        Assert.Contains("can't be opened", CourseArchive.Unpack(Path.Combine(_root, "missing.zip"), Path.Combine(_root, "c")).Problem, StringComparison.Ordinal);

        Directory.CreateDirectory(Into);
        File.WriteAllText(Path.Combine(Into, "already"), "here");
        using var fine = Zip(Text("tiny/manifest.json"));
        Assert.Contains("isn't empty", CourseArchive.Unpack(fine, Into).Problem, StringComparison.Ordinal);
    }

    [Fact]
    public void The_limits_on_the_archive_the_files_and_their_number_are_kept()
    {
        using (var many = Zip([.. Enumerable.Range(0, 11).Select(i => Text($"tiny/{i}.json"))]))
            Assert.Contains("more than 10 files", CourseArchive.Unpack(many, Path.Combine(_root, "a"), Small).Problem, StringComparison.Ordinal);

        var noise = new byte[120_000];
        new Random(1).NextBytes(noise);
        using (var large = Zip(("tiny/noise.bin", noise, 0)))
            Assert.Contains("archive is larger", CourseArchive.Unpack(large, Path.Combine(_root, "b"), Small).Problem, StringComparison.Ordinal);

        // Three files, each within its own limit, are together more than a course may be.
        using var three = Zip(("tiny/a", new byte[19_000], 0), ("tiny/b", new byte[19_000], 0), ("tiny/c", new byte[19_000], 0));
        var into = Path.Combine(_root, "c");
        Assert.Contains("unpacked", CourseArchive.Unpack(three, into, Small).Problem, StringComparison.Ordinal);
        Assert.True(Directory.GetFiles(into, "*", SearchOption.AllDirectories).Sum(file => new FileInfo(file).Length) <= Small.UnpackedBytes);
    }

    [Fact]
    public void A_bomb_is_stopped_by_the_bytes_counted_not_by_what_its_header_says()
    {
        // Thirty megabytes of zeros are a few kilobytes in the archive.
        var bytes = Zip(("tiny/bomb.json", new byte[30 * 1024 * 1024], 0)).ToArray();
        Assert.True(bytes.Length < 100_000);

        using (var honest = new MemoryStream(bytes))
        {
            var into = Path.Combine(_root, "honest");
            Assert.Contains("is larger than 16 MB", CourseArchive.Unpack(honest, into).Problem, StringComparison.Ordinal);
            Assert.True(new FileInfo(Path.Combine(into, "tiny", "bomb.json")).Length <= CourseArchive.MaxFileBytes);
        }

        // The same archive saying the file is one byte long, in the entry and in the directory at the end.
        var size = BitConverter.GetBytes(30 * 1024 * 1024);
        var lying = (byte[])bytes.Clone();
        var patched = 0;
        for (var i = 0; i <= lying.Length - 4; i++)
        {
            if (!lying.AsSpan(i, 4).SequenceEqual(size)) continue;
            BitConverter.GetBytes(1).CopyTo(lying, i);
            patched++;
        }

        Assert.True(patched >= 1);
        using var liar = new MemoryStream(lying);
        var where = Path.Combine(_root, "lying");
        var unpacked = CourseArchive.Unpack(liar, where, Small);
        var written = Directory.Exists(where) ? Directory.GetFiles(where, "*", SearchOption.AllDirectories).Sum(file => new FileInfo(file).Length) : 0;
        Assert.True(written <= Small.FileBytes, $"{written} bytes were written: {unpacked.Problem}");
    }

    /// <summary>The files of C172 PPL: Extreme conditions, by their paths within the course, in the order of their names.</summary>
    private static List<(string Path, byte[] Content)> CourseFiles()
    {
        var course = Checkout.ExtremeFolder;
        return [.. Directory.GetFiles(course, "*", SearchOption.AllDirectories)
            .Select(file => (Path: Path.GetRelativePath(course, file).Replace(Path.DirectorySeparatorChar, '/'), Content: File.ReadAllBytes(file)))
            .OrderBy(file => file.Path, StringComparer.Ordinal)];
    }

    /// <summary>The folders of the course that hold files, by their paths within it.</summary>
    private static List<string> CourseFolders() =>
        [.. CourseFiles().Select(file => file.Path).Where(path => path.Contains('/', StringComparison.Ordinal)).Select(path => path[..path.LastIndexOf('/')]).Distinct().Order(StringComparer.Ordinal)];

    private static byte[] Bytes(string text) => System.Text.Encoding.ASCII.GetBytes(text);

    /// <summary>
    /// The course's folder as each common tool zips it. The Windows and Mac tools can't be run here, so their archives are written by hand,
    /// header by header, as those tools are known to write them; none of these bytes came from the real tool.
    /// </summary>
    private static MemoryStream Dialect(string tool)
    {
        const ushort Fat20 = 0x0014, Fat63 = 0x003F, Unix21 = 0x0315, Unix30 = 0x031E;
        const uint UnixFile = 0x81A40000, UnixFolder = 0x41ED0000;
        const string Id = Checkout.Extreme;
        var files = CourseFiles();
        var folders = CourseFolders();
        var entries = new List<RawEntry>();
        switch (tool)
        {
            // macOS Finder's Compress (Archive Utility): Unix modes, sizes after the data, an entry for every folder, the Finder's own
            // .DS_Store, and beside the course a __MACOSX folder holding an AppleDouble ._name for every file that has extended attributes.
            case "finder":
                byte[] appleDouble = [0x00, 0x05, 0x16, 0x07, 0x00, 0x02, 0x00, 0x00, .. Bytes("Mac OS X        ")];
                entries.Add(new($"{Id}/", [], Unix21, UnixFolder | 0x4000, Deflate: false));
                entries.Add(new($"{Id}/.DS_Store", Bytes("\0\0\0\u0001Bud1"), Unix21, UnixFile | 0x4000, Descriptor: true));
                entries.Add(new("__MACOSX/", [], Unix21, UnixFolder | 0x4000, Deflate: false));
                entries.Add(new($"__MACOSX/{Id}/", [], Unix21, UnixFolder | 0x4000, Deflate: false));
                entries.Add(new($"__MACOSX/{Id}/._.DS_Store", appleDouble, Unix21, UnixFile | 0x4000, Descriptor: true));
                foreach (var folder in folders)
                {
                    entries.Add(new($"{Id}/{folder}/", [], Unix21, UnixFolder | 0x4000, Deflate: false));
                    entries.Add(new($"__MACOSX/{Id}/{folder}/", [], Unix21, UnixFolder | 0x4000, Deflate: false));
                }

                foreach (var (path, content) in files)
                {
                    entries.Add(new($"{Id}/{path}", content, Unix21, UnixFile | 0x4000, Descriptor: true));
                    var slash = path.LastIndexOf('/') + 1;
                    entries.Add(new($"__MACOSX/{Id}/{path[..slash]}._{path[slash..]}", appleDouble, Unix21, UnixFile | 0x4000, Descriptor: true));
                }

                break;

            // Windows Explorer's "Send to: Compressed (zipped) folder": files only, forward slashes, DOS attributes, and whatever hidden
            // files Windows keeps in a folder that was looked at.
            case "explorer":
                entries.AddRange(files.Select(file => new RawEntry($"{Id}/{file.Path}", file.Content, Fat20, 0x20)));
                entries.Add(new($"{Id}/Thumbs.db", Bytes("thumbnails"), Fat20, 0x26));
                entries.Add(new($"{Id}/desktop.ini", Bytes("[.ShellClassInfo]"), Fat20, 0x26));
                entries.Add(new($"{Id}/lessons/Thumbs.db", Bytes("thumbnails"), Fat20, 0x26));
                break;

            // Compress-Archive of Windows PowerShell 5.1: names written with backslashes, no attributes, a folder entry only for an empty folder.
            case "compress-archive":
                entries.AddRange(files.Select(file => new RawEntry($"{Id}\\{file.Path.Replace('/', '\\')}", file.Content, Fat20, 0)));
                entries.Add(new($"{Id}\\images\\", [], Fat20, 0, Deflate: false));
                break;

            // 7-Zip on Windows: an entry for every folder, DOS attributes, an NTFS times field.
            case "7zip-windows":
                byte[] ntfs = [0x0A, 0x00, 0x20, 0x00, 0, 0, 0, 0, 0x01, 0x00, 0x18, 0x00, .. new byte[24]];
                entries.Add(new($"{Id}/", [], Fat63, 0x10, Deflate: false, Extra: ntfs));
                entries.AddRange(folders.Select(folder => new RawEntry($"{Id}/{folder}/", [], Fat63, 0x10, Deflate: false, Extra: ntfs)));
                entries.AddRange(files.Select(file => new RawEntry($"{Id}/{file.Path}", file.Content, Fat63, 0x20, Extra: ntfs)));
                break;

            // Info-ZIP's zip -r on Linux and macOS: Unix modes, an entry for every folder, time and owner fields, and on a Mac the Finder's file.
            case "info-zip":
                var owner = new byte[] { 0x55, 0x54, 0x05, 0x00, 0x03, 0, 0, 0, 0, 0x75, 0x78, 0x0B, 0x00, 0x01, 0x04, 0xE8, 0x03, 0, 0, 0x04, 0xE8, 0x03, 0, 0 };
                entries.Add(new($"{Id}/", [], Unix30, UnixFolder | 0x10, Deflate: false, Extra: owner));
                entries.Add(new($"{Id}/.DS_Store", Bytes("\0\0\0\u0001Bud1"), Unix30, UnixFile, Extra: owner));
                entries.AddRange(folders.Select(folder => new RawEntry($"{Id}/{folder}/", [], Unix30, UnixFolder | 0x10, Deflate: false, Extra: owner)));
                entries.AddRange(files.Select(file => new RawEntry($"{Id}/{file.Path}", file.Content, Unix30, UnixFile, Extra: owner)));
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(tool));
        }

        return RawZip.Write([.. entries]);
    }

    /// <summary>What was unpacked, file by file, with the course it was made of.</summary>
    private void IsTheCourse(UnpackedCourse unpacked)
    {
        Assert.Null(unpacked.Problem);
        Assert.Equal(Path.Combine(Into, Checkout.Extreme), unpacked.Folder);
        var written = Directory.GetFiles(Into, "*", SearchOption.AllDirectories)
            .Select(file => (Path: Path.GetRelativePath(unpacked.Folder!, file).Replace(Path.DirectorySeparatorChar, '/'), Content: File.ReadAllBytes(file)))
            .OrderBy(file => file.Path, StringComparer.Ordinal).ToList();
        // Exactly the course's files, in the course's folder: nothing the tool or the system added, nothing beside it.
        Assert.Equal(CourseFiles().Select(file => file.Path), written.Select(file => file.Path));
        Assert.All(CourseFiles().Zip(written), pair => Assert.Equal(pair.First.Content, pair.Second.Content));
        Assert.Equal([Checkout.Extreme], Directory.GetFileSystemEntries(Into).Select(Path.GetFileName));
        var read = CourseReader.Read(unpacked.Folder!);
        Assert.Null(read.Refused);
        Assert.Equal(Checkout.ExtremeCourse.Curriculum.Lessons.Count, read.Course!.Curriculum.Lessons.Count);
    }

    [Theory]
    [InlineData("finder")]
    [InlineData("explorer")]
    [InlineData("compress-archive")]
    [InlineData("7zip-windows")]
    [InlineData("info-zip")]
    public void A_course_folder_zipped_by_any_common_tool_unpacks_to_the_same_course(string tool)
    {
        using var zip = Dialect(tool);
        Assert.Equal(Checkout.Extreme, CourseId(zip));

        IsTheCourse(CourseArchive.Unpack(zip, Into));
    }

    /// <summary>What <see cref="CourseArchive.CourseId"/> says of an archive held in memory.</summary>
    private string? CourseId(MemoryStream zip)
    {
        Directory.CreateDirectory(_root);
        var file = Path.Combine(_root, Guid.NewGuid().ToString("N") + ".zip");
        File.WriteAllBytes(file, zip.ToArray());
        return CourseArchive.CourseId(file);
    }

    /// <summary>
    /// Only the tools found on this machine, so a missing one is not a test that passes without running. With none of them the theory
    /// has no data, which xunit reports as a failure.
    /// </summary>
    public static TheoryData<string, string> ZipTools()
    {
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        var tools = new TheoryData<string, string>();
        foreach (var (tool, arguments) in new[] { ("7z", "a -tzip {0} {1}"), ("bsdtar", "--format zip -cf {0} {1}"), ("zip", "-r {0} {1}") })
        {
            if (folders.Any(folder => File.Exists(Path.Combine(folder, tool)) || File.Exists(Path.Combine(folder, tool + ".exe")))) tools.Add(tool, arguments);
        }

        return tools;
    }

    /// <summary>The tools that are on this machine are run for real: 7-Zip and libarchive's bsdtar, which Linux file managers pack with.</summary>
    [Theory]
    [MemberData(nameof(ZipTools))]
    public void A_course_folder_zipped_by_a_tool_installed_here_unpacks_to_the_same_course(string tool, string arguments)
    {
        var work = Directory.CreateDirectory(Path.Combine(_root, "work")).FullName;
        foreach (var (path, content) in CourseFiles())
        {
            var copy = Path.Combine(work, Checkout.Extreme, path);
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.WriteAllBytes(copy, content);
        }

        var archive = Path.Combine(_root, "made.zip");
        using (var run = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(tool, string.Format(System.Globalization.CultureInfo.InvariantCulture, arguments, archive, Checkout.Extreme))
            {
                WorkingDirectory = work, RedirectStandardOutput = true, RedirectStandardError = true,
            })!)
        {
            run.StandardOutput.ReadToEnd();
            run.WaitForExit();
            Assert.Equal(0, run.ExitCode);
        }

        IsTheCourse(CourseArchive.Unpack(archive, Into));
    }

    [Fact]
    public void What_a_system_or_a_tool_adds_is_passed_over_wherever_it_lies_and_never_written()
    {
        // In any case of the letters, at the top, deep inside, and whatever it claims to be: a link, a path out of the folder.
        using var zip = Zip(
            Text(".DS_Store", "finder"), Text("__MACOSX/._tiny", "fork"), Text("__MACOSX/../../evil.json", "evil"), Text("tiny/manifest.json"),
            Text("tiny/lessons/a.json"), Text("tiny/lessons/._a.json", "fork"), Text("tiny/lessons/THUMBS.DB", "thumbs"), Text("tiny/Desktop.ini", "ini"),
            Text("tiny/images/.directory", "dolphin"), Text("tiny/__MACOSX/deep/file.json", "x"), Text("tiny/.DS_Store", "/etc/passwd", UnixLink), Text("Thumbs.db", "thumbs"));

        var unpacked = CourseArchive.Unpack(zip, Into);

        Assert.Null(unpacked.Problem);
        Assert.Equal(["tiny/lessons/a.json", "tiny/manifest.json"],
            Directory.GetFiles(Into, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(Into, file).Replace(Path.DirectorySeparatorChar, '/')).Order(StringComparer.Ordinal));
        Assert.Empty(Outside());
        // A folder that held only such a file is not made either.
        Assert.False(Directory.Exists(Path.Combine(Into, "tiny", "images")));
    }

    [Fact]
    public void Passing_over_what_a_tool_adds_lets_nothing_else_in()
    {
        // A second real folder beside the course is still one too many, with or without a Mac's folder there.
        using (var two = Zip(Text("__MACOSX/one/._manifest.json"), Text("one/manifest.json"), Text("two/manifest.json")))
            Assert.Contains("one folder", CourseArchive.Unpack(two, Path.Combine(_root, "a")).Problem, StringComparison.Ordinal);
        // A file at the top that is not a leftover is still refused.
        using (var loose = Zip(Text("tiny/manifest.json"), Text("notes.txt")))
            Assert.Contains("one folder", CourseArchive.Unpack(loose, Path.Combine(_root, "b")).Problem, StringComparison.Ordinal);
        // An archive of leftovers alone holds no course.
        using (var none = Zip(Text("__MACOSX/._x"), Text(".DS_Store")))
        {
            Assert.Contains("holds no course", CourseArchive.Unpack(none, Path.Combine(_root, "c")).Problem, StringComparison.Ordinal);
            Assert.Null(CourseId(none));
        }

        // A link is refused whoever zipped it, and so is a name that only looks like a leftover's.
        using (var link = RawZip.Write(new RawEntry("tiny/manifest.json", Bytes("{}"), 0x031E, 0x81A40000), new RawEntry("tiny/images/passwd.png", Bytes("/etc/passwd"), 0x031E, 0xA1FF0000, Deflate: false)))
            Assert.Contains("link or a special file", CourseArchive.Unpack(link, Path.Combine(_root, "d")).Problem, StringComparison.Ordinal);
        using (var near = Zip(Text("tiny/manifest.json"), Text("tiny/_MACOSX/x.json"), Text("tiny/.DS_Store.json"), Text("tiny/.hidden")))
        {
            var into = Path.Combine(_root, "e");
            Assert.Null(CourseArchive.Unpack(near, into).Problem);
            Assert.Equal(4, Directory.GetFiles(into, "*", SearchOption.AllDirectories).Length);
        }

        // Backslashes written by a Windows tool are separators, and the limits count what is written.
        using var windows = RawZip.Write(new RawEntry("tiny\\manifest.json", Bytes("{}"), 0x0014, 0), new RawEntry("tiny\\lessons\\a.json", new byte[30_000], 0x0014, 0));
        Assert.Equal("tiny", CourseId(windows));
        Assert.Contains("is larger than", CourseArchive.Unpack(windows, Path.Combine(_root, "f"), Small).Problem, StringComparison.Ordinal);
        Assert.False(File.Exists(Path.Combine(_root, "f", "tiny\\manifest.json")));
        Assert.True(File.Exists(Path.Combine(_root, "f", "tiny", "manifest.json")));
    }

    [Fact]
    public void The_writer_packs_the_folder_as_it_is_taken_without_leftovers_and_without_following_links()
    {
        var folder = Path.Combine(_root, "source", "tiny");
        Directory.CreateDirectory(Path.Combine(folder, "lessons"));
        Directory.CreateDirectory(Path.Combine(folder, "__MACOSX"));
        File.WriteAllText(Path.Combine(folder, "manifest.json"), "{}");
        File.WriteAllText(Path.Combine(folder, "lessons", "a.json"), "{}");
        File.WriteAllText(Path.Combine(folder, "lessons", "._a.json"), "fork");
        File.WriteAllText(Path.Combine(folder, ".DS_Store"), "finder");
        File.WriteAllText(Path.Combine(folder, "__MACOSX", "x"), "x");
        var secret = Path.Combine(_root, "secret");
        Directory.CreateDirectory(secret);
        File.WriteAllText(Path.Combine(secret, "key.json"), "secret");
        File.CreateSymbolicLink(Path.Combine(folder, "lessons", "key.json"), Path.Combine(secret, "key.json"));
        Directory.CreateSymbolicLink(Path.Combine(folder, "images"), secret);
        var archive = Path.Combine(_root, "tiny.zip");

        CourseArchiveWriter.Write(folder + Path.DirectorySeparatorChar, archive, DateTimeOffset.UnixEpoch.AddYears(30));

        using (var zip = ZipFile.OpenRead(archive)) Assert.Equal(["tiny/lessons/a.json", "tiny/manifest.json"], zip.Entries.Select(entry => entry.FullName));
        var unpacked = CourseArchive.Unpack(archive, Into);
        Assert.Equal(Path.Combine(Into, "tiny"), unpacked.Folder);
        Assert.Equal("tiny", CourseArchive.CourseId(archive));
    }
}
