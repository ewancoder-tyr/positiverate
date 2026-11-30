namespace PositiveRate.Server;

/// <summary>
/// A student's records copied into their own database file and back: the progress inside a backup.
/// Telemetry is not in it: the backup carries the telemetry store's files beside this one.
/// </summary>
public interface IBackupStore
{
    /// <summary>The file must not exist yet.</summary>
    void Write(string userId, string file);

    /// <summary>
    /// Only the given recordings, with their marks, their earlier grades, and their flights: what a problem report carries.
    /// The file must not exist yet. A recording still running is written as it is given here, so the file reads as finished.
    /// </summary>
    void WriteRecordings(IReadOnlyList<Attempt> sittings, string file);

    /// <summary>What a backup's file holds. A backup made by an earlier school is upgraded in place first.</summary>
    /// <exception cref="InvalidRequestException">The file is not a backup's, or a newer school made it.</exception>
    BackupRecords Read(string file);

    /// <summary>
    /// Replaces every record of the user's with those of a backup, all or nothing. The flight being flown right now stays,
    /// and the backup's records become the user's whoever they belonged to.
    /// </summary>
    void Restore(string userId, string file, string? keepFlightId);
}

/// <summary>Recordings counts each recording once, however many times it was continued.</summary>
public sealed record BackupRecords(IReadOnlyList<string> FlightIds, int Recordings);
