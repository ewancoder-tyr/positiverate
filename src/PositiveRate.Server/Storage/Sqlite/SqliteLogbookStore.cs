namespace PositiveRate.Server;

public sealed class SqliteLogbookStore(SqliteDatabase db) : ILogbookStore
{
    public KeptLog? GetRecordingLog(string attemptId) =>
        db.Query("SELECT version, stretch_json FROM recording_log WHERE attempt_id = $a", [attemptId], r => new KeptLog(r.GetInt32(0), r.GetString(1))).FirstOrDefault();

    public void SaveRecordingLog(string attemptId, int version, string stretchJson) =>
        db.Execute("INSERT INTO recording_log (attempt_id, version, stretch_json) VALUES ($a, $b, $c) ON CONFLICT (attempt_id) DO UPDATE SET version = $b, stretch_json = $c", attemptId, version, stretchJson);

    public KeptLog? GetLogCache(string flightId) =>
        db.Query("SELECT version, entries_json FROM log_cache WHERE flight_id = $a", [flightId], r => new KeptLog(r.GetInt32(0), r.GetString(1))).FirstOrDefault();

    public void SaveLogCache(string flightId, int version, string entriesJson) =>
        db.Execute("INSERT INTO log_cache (flight_id, version, entries_json) VALUES ($a, $b, $c) ON CONFLICT (flight_id) DO UPDATE SET version = $b, entries_json = $c", flightId, version, entriesJson);

    public IReadOnlySet<string> HiddenLogEntries(string userId) =>
        db.Query("SELECT entry_id FROM log_hidden WHERE user_id = $a", [userId], r => r.GetString(0)).ToHashSet();

    public void SetLogEntryHidden(string userId, string entryId, bool hidden)
    {
        if (hidden) db.Execute("INSERT OR IGNORE INTO log_hidden (user_id, entry_id) VALUES ($a, $b)", userId, entryId);
        else db.Execute("DELETE FROM log_hidden WHERE user_id = $a AND entry_id = $b", userId, entryId);
    }
}
