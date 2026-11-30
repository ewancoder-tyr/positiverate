namespace PositiveRate.Publishing;

public enum PublishOutcome
{
    Published,

    /// <summary>The course, or its version, is not one the catalog takes. The message is for the author, who can cure it.</summary>
    Refused,

    /// <summary>The course was fine and the publishing was not: a line could not be spoken, a file could not be written. The author can't cure it.</summary>
    Failed,
}

/// <summary>What came of publishing a course. Nothing was changed in the catalog unless the outcome is <see cref="PublishOutcome.Published"/>.</summary>
/// <param name="Message">Why it was refused or failed, for a person to read. Empty when it was published.</param>
/// <param name="Entry">The course as the catalog now lists it, when it was published.</param>
/// <param name="Voice">The fallback audio: how many lines were given some, and how many of them were spoken now, when it got that far.</param>
/// <param name="OwnVoice">How many audio files of lines the course's voices hold, all voices together, which were kept.</param>
/// <param name="Dropped">How many files and folders of the author's voice folder were left out, because they name no line the course says.</param>
public sealed record PublishResult(PublishOutcome Outcome, string Message, CatalogEntry? Entry = null, Voicing? Voice = null, int OwnVoice = 0, int Dropped = 0)
{
    public static PublishResult Refused(string why) => new(PublishOutcome.Refused, why);

    public static PublishResult Failed(string why) => new(PublishOutcome.Failed, why);
}
