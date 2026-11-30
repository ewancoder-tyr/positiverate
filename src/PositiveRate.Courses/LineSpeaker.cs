namespace PositiveRate.Courses;

/// <param name="File">Where the audio is to be written.</param>
public sealed record LineToSpeak(string Text, string File);

/// <summary>A line could not be spoken. The message says which and why.</summary>
public sealed class SpeechException : Exception
{
    public SpeechException()
    {
    }

    public SpeechException(string message) : base(message)
    {
    }

    public SpeechException(string message, Exception inner) : base(message, inner)
    {
    }
}

/// <summary>
/// Turns lines into audio. The catalog's is Piper (<see cref="PiperSpeaker"/>); a test's writes made-up files.
/// It is asked for many lines at once, because loading a voice costs more than speaking a line.
/// </summary>
public interface ILineSpeaker
{
    /// <summary>
    /// A name for the voice and the way the audio is made, usable as a folder's name. Audio is kept per voice: a different voice, or the same
    /// one encoded differently, has a different name, and every line is then spoken again.
    /// </summary>
    string Voice { get; }

    /// <summary>Speaks every line into its file, as mp3. A line that could not be spoken is an error, never a missing file.</summary>
    /// <exception cref="SpeechException">A line could not be spoken.</exception>
    Task SpeakAsync(IReadOnlyList<LineToSpeak> lines, CancellationToken ct);
}
