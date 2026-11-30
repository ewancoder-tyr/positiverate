using System.IO.Compression;

namespace PositiveRate.Publishing.Tests;

/// <summary>A test's own folder, deleted when the test ends, with the courses the test makes in it.</summary>
public sealed class Scratch : IDisposable
{
    /// <summary>The three lines the three-line course says, and one line the school itself says, as these tests have it.</summary>
    public const string Ten = "Maintain straight and level for ten seconds.";
    public const string Thirty = "Maintain straight and level for thirty seconds. Eyes outside, with only a glance at the instruments.";
    public const string Establish = "Establish straight and level flight.";
    public const string Passed = "Passed.";

    public static readonly IReadOnlySet<string> EngineLines = new HashSet<string> { Passed, "Again." };

    public string Root { get; } = Path.Combine(Path.GetTempPath(), "positiverate-publishing-" + Guid.NewGuid().ToString("N"));

    public Scratch() => Directory.CreateDirectory(Root);

    public void Dispose()
    {
        if (Directory.Exists(Root)) Directory.Delete(Root, true);
    }

    public string In(params string[] parts) => Path.Combine([Root, .. parts]);

    /// <summary>
    /// The three-line course of the tests' fixtures (no course of the school), copied under another id and version, as an author's folder.
    /// These tests name every line that is spoken and count them, which none of our own courses allows; each test adds its own voice.
    /// </summary>
    public string Course(string id, int version = 1)
    {
        var folder = In("authors", Guid.NewGuid().ToString("N"), id);
        Copy(Path.Combine(CheckoutRoot(), "tests", "fixtures", "courses", "test"), folder);
        var manifest = Path.Combine(folder, "manifest.json");
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace("\"id\": \"test\"", $"\"id\": \"{id}\"", StringComparison.Ordinal).Replace("\"version\": 1", $"\"version\": {version}", StringComparison.Ordinal));
        return folder;
    }

    /// <summary>A course folder as the archive of it.</summary>
    public string Zipped(string folder)
    {
        var file = In(Guid.NewGuid().ToString("N") + ".zip");
        ZipFile.CreateFromDirectory(folder, file, CompressionLevel.Optimal, includeBaseDirectory: true);
        return file;
    }

    public static string CheckoutRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "PositiveRate.slnx"))) dir = dir.Parent;
        return dir.FullName;
    }

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.GetFiles(from)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var folder in Directory.GetDirectories(from)) Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
    }
}

/// <summary>A speaker that speaks nothing: it writes what it was asked to say into the file, and remembers it.</summary>
public sealed class FakeSpeaker(string voice = "fake-voice") : ILineSpeaker
{
    public string Voice { get; } = voice;

    /// <summary>Every line it was asked for, in order.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>A line it passes over without a word: no file is written.</summary>
    public string? PassesOver { get; init; }

    /// <summary>It fails on every call.</summary>
    public bool Breaks { get; init; }

    public Task SpeakAsync(IReadOnlyList<LineToSpeak> lines, CancellationToken ct)
    {
        if (Breaks) throw new SpeechException("The speaker is broken.");

        foreach (var line in lines)
        {
            Asked.Add(line.Text);
            if (line.Text != PassesOver) File.WriteAllText(line.File, Audio(line.Text));
        }

        return Task.CompletedTask;
    }

    public string Audio(string text) => $"{Voice} says: {text}";
}
