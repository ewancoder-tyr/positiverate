using PositiveRate.Server;
using Xunit;

namespace PositiveRate.Publish.Tests;

/// <summary>The command line: what it understands, what it says, and how it ends.</summary>
public sealed class PublishToolTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "positiverate-publish-" + Guid.NewGuid().ToString("N"));
    private readonly StringWriter _output = new();
    private readonly StringWriter _errors = new();
    private PiperOptions? _piper;

    public PublishToolTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        _output.Dispose();
        _errors.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, true);
    }

    private sealed class WritingSpeaker : ILineSpeaker
    {
        public string Voice => "written";

        public Task SpeakAsync(IReadOnlyList<LineToSpeak> lines, CancellationToken ct)
        {
            foreach (var line in lines) File.WriteAllText(line.File, line.Text);
            return Task.CompletedTask;
        }
    }

    private Task<int> Run(params string[] args) =>
        new PublishTool(_output, _errors, EngineLines.All, options =>
        {
            _piper = options;
            return new WritingSpeaker();
        }).RunAsync(args, _root, CancellationToken.None);

    /// <summary>C172 PPL: Extreme conditions as the checkout has it: the course these tests publish, under another id.</summary>
    private static readonly CoursePackage Extreme = new(Path.Combine(OurCourseLinesTests.CheckoutRoot(), "courses", OurCourseLinesTests.ExtremeId));

    /// <summary>How many lines of it are given audio.</summary>
    private static readonly int Lines = Extreme.Prompts.Count;

    /// <summary>The course under another id and version, in a folder relative to where the tool runs, without the voice it carries in the checkout: the tests count what the tool speaks.</summary>
    private string Course(string id, int version = 1)
    {
        var folder = Path.Combine(_root, $"v{version}", id);
        foreach (var file in Directory.GetFiles(Extreme.Folder, "*", SearchOption.AllDirectories))
        {
            var path = Path.GetRelativePath(Extreme.Folder, file);
            if (path.StartsWith("voice", StringComparison.Ordinal)) continue;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(folder, path))!);
            File.Copy(file, Path.Combine(folder, path));
        }

        var manifest = Path.Combine(folder, "manifest.json");
        // The copy has no voice, so it names no default one either.
        var text = File.ReadAllText(manifest).Replace(",\n  \"defaultVoice\": \"us\"", "", StringComparison.Ordinal);
        Assert.DoesNotContain("defaultVoice", text, StringComparison.Ordinal);
        Assert.Contains($"\"id\": \"{Extreme.Id}\"", text, StringComparison.Ordinal);
        Assert.Contains($"\"version\": {Extreme.Manifest.Version},", text, StringComparison.Ordinal);
        File.WriteAllText(manifest, text.Replace($"\"id\": \"{Extreme.Id}\"", $"\"id\": \"{id}\"", StringComparison.Ordinal).Replace($"\"version\": {Extreme.Manifest.Version},", $"\"version\": {version},", StringComparison.Ordinal));
        return Path.Combine($"v{version}", id);
    }

    [Fact]
    public async Task Publish_says_what_was_published_and_ends_with_zero()
    {
        var code = await Run("publish", Course("sky"), "--catalog", "catalog", "--official");

        Assert.Equal(PublishTool.Done, code);
        Assert.Contains($"Published sky version 1 (official, course format {CourseFormat.Needed(Extreme.Manifest with { DefaultVoice = null })}): {Extreme.Manifest.Title}.", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains($"{Lines} lines have fallback audio: {Lines} spoken now, 0 spoken before. Voice: written.", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("sky-1.zip", _output.ToString(), StringComparison.Ordinal);
        Assert.Empty(_errors.ToString());
        Assert.True(File.Exists(Path.Combine(_root, "catalog", "sky-1.zip")));
        Assert.True(File.Exists(Path.Combine(_root, "catalog", "index.json")));
    }

    [Fact]
    public async Task Piper_is_looked_for_in_the_checkouts_tools_unless_said_otherwise()
    {
        await Run("publish", Course("sky"), "--catalog", "catalog");
        Assert.Equal(Path.Combine(_root, "tools", "piper", "voice.onnx"), _piper!.Model);
        Assert.Equal("lame", _piper.Lame);

        await Run("publish", Course("sea"), "--catalog", "catalog", "--piper", "/opt/piper", "--voice-model", "voices/amy.onnx", "--lame", "/opt/lame");
        Assert.Equal(new PiperOptions("/opt/piper", Path.Combine(_root, "voices", "amy.onnx"), "/opt/lame"), _piper);
    }

    [Fact]
    public async Task The_cache_and_the_work_folder_go_where_they_are_told()
    {
        await Run("publish", Course("sky"), "--catalog", "catalog", "--cache", "spoken", "--work", "bench");

        Assert.Equal(Lines, Directory.GetFiles(Path.Combine(_root, "spoken", "written")).Length);
        Assert.True(Directory.Exists(Path.Combine(_root, "bench")));
        Assert.Equal(["index.json", "sky-1.zip"], Directory.GetFileSystemEntries(Path.Combine(_root, "catalog")).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_refused_course_ends_with_one_and_says_why()
    {
        var course = Course("sky");
        await Run("publish", course, "--catalog", "catalog");

        var code = await Run("publish", course, "--catalog", "catalog");

        Assert.Equal(PublishTool.NotDone, code);
        Assert.StartsWith("Refused: The catalog already has version 1 of 'sky'", _errors.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task List_and_unpublish_show_and_change_the_catalog()
    {
        Assert.Equal(PublishTool.Done, await Run("list", "--catalog", "catalog"));
        Assert.Contains("The catalog is empty.", _output.ToString(), StringComparison.Ordinal);

        await Run("publish", Course("sky"), "--catalog", "catalog");
        await Run("publish", Course("sky", 2), "--catalog", "catalog");
        _output.GetStringBuilder().Clear();
        Assert.Equal(PublishTool.Done, await Run("list", "--catalog", "catalog"));
        Assert.Contains($"sky version 1 (community, course format {CourseFormat.Needed(Extreme.Manifest with { DefaultVoice = null })}): {Extreme.Manifest.Title}, 1 stages, 6 lessons", _output.ToString(), StringComparison.Ordinal);
        Assert.Contains("sky version 2", _output.ToString(), StringComparison.Ordinal);

        Assert.Equal(PublishTool.Done, await Run("unpublish", "sky", "2", "--catalog", "catalog"));
        Assert.False(File.Exists(Path.Combine(_root, "catalog", "sky-2.zip")));
        Assert.Equal(PublishTool.NotDone, await Run("unpublish", "sky", "2", "--catalog", "catalog"));
        Assert.Contains("has no version 2 of 'sky'", _errors.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("No command was given.")]
    [InlineData("is not a command", "fly")]
    [InlineData("--catalog <folder> is needed", "publish", "sky")]
    [InlineData("publish takes one course folder or archive", "publish", "--catalog", "catalog")]
    [InlineData("--loud is not an option of publish", "publish", "sky", "--catalog", "catalog", "--loud", "yes")]
    [InlineData("--catalog needs a value", "list", "--catalog")]
    [InlineData("--catalog is given twice", "list", "--catalog", "a", "--catalog", "b")]
    [InlineData("unpublish takes a course id and a version", "unpublish", "sky", "two", "--catalog", "catalog")]
    [InlineData("list takes no words", "list", "everything", "--catalog", "catalog")]
    public async Task A_command_line_that_is_not_understood_ends_with_two_and_the_usage(string said, params string[] args)
    {
        Assert.Equal(PublishTool.Misused, await Run(args));
        Assert.Contains(said, _errors.ToString(), StringComparison.Ordinal);
        Assert.Contains("publish <course folder or archive> --catalog <folder>", _errors.ToString(), StringComparison.Ordinal);
        Assert.False(Directory.Exists(Path.Combine(_root, "catalog")));
    }

    [Fact]
    public async Task Help_is_not_a_mistake()
    {
        Assert.Equal(PublishTool.Done, await Run("help"));
        Assert.Contains("unpublish <course id> <version>", _output.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_damaged_index_ends_with_one()
    {
        Directory.CreateDirectory(Path.Combine(_root, "catalog"));
        File.WriteAllText(Path.Combine(_root, "catalog", "index.json"), "{");

        Assert.Equal(PublishTool.NotDone, await Run("list", "--catalog", "catalog"));
        Assert.Equal(PublishTool.NotDone, await Run("publish", Course("sky"), "--catalog", "catalog"));
        Assert.Contains("index can't be read", _errors.ToString(), StringComparison.Ordinal);
    }
}
