using System.Globalization;

namespace PositiveRate.Courses;

/// <summary>Makes an Opus file of a line's mp3. A publisher is given one when the courses it publishes are to carry their audio as Opus.</summary>
public interface IOpusEncoder
{
    /// <summary>What tells this encoder's audio from another's: audio encoded differently is other audio, and is kept apart.</summary>
    string Name { get; }

    /// <exception cref="SpeechException">The file could not be encoded.</exception>
    Task EncodeAsync(string mp3, string opus, CancellationToken ct);
}

/// <summary>
/// Opus by ffmpeg with libopus: one channel, tuned for speech, at a low bit rate, which for a spoken line is about a third of the mp3's
/// size. A release's audio is made the same way (<c>packaging/opus-audio.py</c>).
/// </summary>
/// <param name="ffmpeg">A bare name is looked up on the PATH.</param>
public sealed class FfmpegOpus(string ffmpeg, int kbps) : IOpusEncoder
{
    public string Name => $"opus-{kbps}k";

    public async Task EncodeAsync(string mp3, string opus, CancellationToken ct)
    {
        await ProcessRun.RunAsync(ffmpeg,
            ["-loglevel", "error", "-y", "-i", mp3, "-ac", "1", "-c:a", "libopus", "-b:a", kbps.ToString(CultureInfo.InvariantCulture) + "k", "-application", "voip", "-f", "opus", opus], null, ct);
        if (!File.Exists(opus) || !CourseVoiceFolder.LooksRight(opus)) throw new SpeechException($"ffmpeg made no Opus file of {Path.GetFileName(mp3)}.");
    }
}
