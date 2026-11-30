using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace PositiveRate.Courses;

/// <param name="Model">The voice model (an .onnx file, with its .onnx.json beside it).</param>
/// <param name="Lame">The mp3 encoder: lame, or ffmpeg (told from lame by its name). A bare name is looked up on the PATH.</param>
public sealed record PiperOptions(string Piper, string Model, string Lame = "lame");

/// <summary>
/// Speaks lines with a local Piper voice. It is the one place that runs Piper. Piper writes a wav; lame (or ffmpeg) makes a mono
/// 48 kbit/s mp3 of it, as the school's fallback voice pack is made (dev/voice/piper-pack.mjs).
/// One Piper speaks all the lines, loading the voice once: it uses every core, and several at once were measured to be slower
/// (120 lines in 15 s by one, 20 s by two to sixteen). The mp3s are then encoded many at a time.
/// A Piper that does not take its lines as JSON (<see cref="PiperProbe"/>) is run once for each line instead.
/// </summary>
public sealed class PiperSpeaker : ILineSpeaker
{
    /// <summary>In kbit/s. Part of the voice's name: audio encoded differently is other audio.</summary>
    private const int BitRate = 48;

    private readonly PiperOptions _options;
    private readonly Lazy<string> _voice;
    private readonly Lazy<Task<bool>> _takesJson;

    public PiperSpeaker(PiperOptions options)
    {
        _options = options;
        _voice = new Lazy<string>(Name);
        _takesJson = new Lazy<Task<bool>>(() => PiperProbe.TakesJsonAsync(options.Piper));
    }

    public string Voice => _voice.Value;

    public async Task SpeakAsync(IReadOnlyList<LineToSpeak> lines, CancellationToken ct)
    {
        if (lines.Count == 0) return;

        if (await _takesJson.Value) await AllAtOnceAsync(lines, ct);
        else foreach (var line in lines) await WavAsync(line.Text, Wav(line), ct);

        await Parallel.ForEachAsync(lines, ct, async (line, stop) =>
        {
            if (!File.Exists(Wav(line))) throw new SpeechException($"Piper made no audio for the line: {line.Text}");

            await ProcessRun.RunAsync(_options.Lame, EncoderArguments(Wav(line), line.File), null, stop);
            File.Delete(Wav(line));
        });
    }

    /// <summary>Speaks one line into a wav with Piper alone: for a line a school must say now and has no audio of.</summary>
    /// <exception cref="SpeechException">The line could not be spoken.</exception>
    public async Task WavAsync(string text, string file, CancellationToken ct)
    {
        // Piper reads one line of text as one utterance: a line break inside would make two.
        var line = text.ReplaceLineEndings(" ");
        await ProcessRun.RunAsync(_options.Piper, ["--model", _options.Model, "--output_file", file], line + "\n", ct);
        if (!File.Exists(file)) throw new SpeechException($"Piper made no audio for the line: {text}");
    }

    private static string Wav(LineToSpeak line) => line.File + ".wav";

    /// <summary>Piper reads one JSON row per line: the text and the file to write.</summary>
    private Task AllAtOnceAsync(IReadOnlyList<LineToSpeak> lines, CancellationToken ct)
    {
        var rows = new StringBuilder();
        foreach (var line in lines) rows.Append(JsonSerializer.Serialize(new { text = line.Text, output_file = Wav(line) })).Append('\n');
        return ProcessRun.RunAsync(_options.Piper, ["--model", _options.Model, "--json-input"], rows.ToString(), ct);
    }

    private string[] EncoderArguments(string wav, string mp3)
    {
        var rate = BitRate.ToString(CultureInfo.InvariantCulture);
        return Path.GetFileNameWithoutExtension(_options.Lame).StartsWith("ffmpeg", StringComparison.OrdinalIgnoreCase)
            ? ["-loglevel", "error", "-y", "-i", wav, "-ac", "1", "-b:a", rate + "k", "-f", "mp3", mp3]
            : ["--quiet", "-m", "m", "-b", rate, wav, mp3];
    }

    /// <summary>Includes a hash of the model's bytes: a retrained model of the same name is another voice.</summary>
    private string Name()
    {
        try
        {
            using var model = File.OpenRead(_options.Model);
            var hash = Convert.ToHexStringLower(SHA256.HashData(model))[..12];
            return $"{Dataset()}-{hash}-{BitRate}k";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw new SpeechException($"The Piper voice model can't be read: {e.Message}", e);
        }
    }

    private string Dataset()
    {
        var about = _options.Model + ".json";
        if (File.Exists(about))
        {
            try
            {
                using var document = JsonDocument.Parse(File.ReadAllBytes(about));
                if (document.RootElement.TryGetProperty("dataset", out var dataset) && dataset.GetString() is { Length: > 0 } name)
                    return new string([.. name.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-')]);
            }
            catch (JsonException)
            {
            }
        }

        return "piper";
    }
}
