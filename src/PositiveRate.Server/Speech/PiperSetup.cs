using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>
/// Available needs all three: the Piper program, a voice model, and a program that makes mp3 (lame or ffmpeg).
/// Problem says in words what is missing.
/// </summary>
public sealed record PiperStatus(bool Available, string? Piper, string? Model, string? Encoder, string? Problem);

/// <summary>
/// Finds Piper on this computer. The three paths come from configuration (<c>Speech:PiperPath</c>, <c>Speech:VoicePath</c>,
/// <c>Speech:EncoderPath</c>) and from nowhere else: a page of a school without login must never set the path of a program the school runs.
/// What is not set, or not there, is looked for: the program on the system's PATH (taken only when it identifies itself as Piper,
/// <see cref="PiperProbe"/>), a voice model in the few folders Piper's packages use, lame or ffmpeg on the PATH.
/// What was found is kept until it is looked for again, so a prompt in flight never waits for a search.
/// </summary>
public sealed class PiperSetup(IConfiguration config, IWebHostEnvironment env)
{
    private static readonly string[] PiperNames = ["piper-tts", "piper"];
    private static readonly string[] EncoderNames = ["lame", "ffmpeg"];

    /// <summary>How far below a shared folder of voices a model is looked for: they are kept by language, region, and voice.</summary>
    private const int SharedDepth = 4;

    /// <summary><c>Speech:LookForPiper</c> set to false leaves it at what is configured.</summary>
    private readonly bool _look = !string.Equals(config["Speech:LookForPiper"], "false", StringComparison.OrdinalIgnoreCase);

    private readonly Lock _finding = new();
    private Found? _found;

    private sealed record Found(PiperStatus Status, PiperSpeaker? Live, PiperSpeaker? Voicing);

    /// <summary>What was found when last looked for.</summary>
    public PiperStatus Status => Current.Status;

    /// <summary>Speaks one line now, as a wav. Needs only Piper and a voice model. Null when either is missing.</summary>
    public PiperSpeaker? Live => Current.Live;

    /// <summary>Makes mp3 files for a course. Null unless everything it needs was found.</summary>
    public PiperSpeaker? Voicing => Current.Voicing;

    /// <summary>Looks again, for a Piper installed since the school started.</summary>
    public PiperStatus Find()
    {
        var found = Look();
        lock (_finding) _found = found;
        return found.Status;
    }

    private Found Current
    {
        get
        {
            lock (_finding) return _found ??= Look();
        }
    }

    private Found Look()
    {
        var piper = Configured("Speech:PiperPath") ?? (_look ? OnPath(PiperNames, program => PiperProbe.IsPiperAsync(program).GetAwaiter().GetResult()) : null);
        var model = Configured("Speech:VoicePath") ?? (_look && piper is not null ? Model(piper) : null);
        var encoder = Configured("Speech:EncoderPath") ?? (_look ? OnPath(EncoderNames, _ => true) : null);
        var problem =
            piper is null ? "Piper was not found on this computer."
            : model is null ? "Piper was found, but no voice model for it. Set Speech:VoicePath to an .onnx voice file."
            : encoder is null ? "Piper was found, but neither lame nor ffmpeg, one of which is needed to make mp3 files."
            : null;
        var live = piper is not null && model is not null ? new PiperSpeaker(new PiperOptions(piper, model, encoder ?? EncoderNames[0])) : null;
        return new Found(new PiperStatus(problem is null, piper, model, encoder, problem), live, problem is null ? live : null);
    }

    /// <summary>Null when the path is not set or nothing is there.</summary>
    private string? Configured(string key)
    {
        if (config[key] is not { Length: > 0 } path) return null;

        var full = Path.GetFullPath(path, env.ContentRootPath);
        return File.Exists(full) ? full : null;
    }

    private static string? OnPath(string[] names, Func<string, bool> passes)
    {
        var folders = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        var endings = OperatingSystem.IsWindows() ? new[] { ".exe", "" } : [""];
        return names.SelectMany(name => folders.SelectMany(folder => endings.Select(ending => Path.Combine(folder, name + ending))))
            .FirstOrDefault(file => File.Exists(file) && passes(file));
    }

    /// <summary>Looks where Piper's packages keep models: beside the program or one folder up, or in the shared folders. An English voice before any other, then by name.</summary>
    private static string? Model(string piper)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        (string? Folder, int Depth)[] places =
        [
            (Path.GetDirectoryName(piper), 0), (Path.GetDirectoryName(Path.GetDirectoryName(piper)), 0),
            (Path.Combine(home, ".local", "share", "piper"), SharedDepth), (Path.Combine(home, ".local", "share", "piper-voices"), SharedDepth),
            ("/usr/share/piper-voices", SharedDepth), ("/usr/local/share/piper-voices", SharedDepth),
        ];
        return places.Where(place => place.Folder is not null && Directory.Exists(place.Folder)).SelectMany(place => Models(place.Folder!, place.Depth))
            .OrderBy(file => !Path.GetFileName(file).StartsWith("en", StringComparison.OrdinalIgnoreCase))
            .ThenBy(file => file, StringComparer.Ordinal)
            .FirstOrDefault();
    }

    /// <summary>A model is an .onnx file with its .onnx.json beside it.</summary>
    private static IEnumerable<string> Models(string folder, int depth)
    {
        try
        {
            return [.. Directory.EnumerateFiles(folder, "*.onnx", new EnumerationOptions { RecurseSubdirectories = depth > 0, MaxRecursionDepth = depth, IgnoreInaccessible = true }).Where(file => File.Exists(file + ".json"))];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
