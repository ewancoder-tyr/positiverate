namespace PositiveRate.Server;

/// <summary>
/// What the logbook keeps besides the recordings it is derived from: the line worked out for a finished recording, the stretches worked out
/// for the whole flight it was made on, and which entries the student hid.
/// </summary>
public interface ILogbookStore
{
    /// <summary>Whatever version of the logbook worked it out. Null when none was kept.</summary>
    KeptLog? GetRecordingLog(string attemptId);
    void SaveRecordingLog(string attemptId, int version, string stretchJson);

    /// <summary>The stretches of a whole flight, whatever version of the logbook worked them out. Null when none were kept.</summary>
    KeptLog? GetLogCache(string flightId);
    void SaveLogCache(string flightId, int version, string entriesJson);
    IReadOnlySet<string> HiddenLogEntries(string userId);
    void SetLogEntryHidden(string userId, string entryId, bool hidden);
}

/// <summary>What the logbook worked out once and kept, with the version of the logbook that did.</summary>
public sealed record KeptLog(int Version, string Json);
