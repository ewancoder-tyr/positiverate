using Microsoft.Data.Sqlite;

namespace PositiveRate.Server;

/// <summary>
/// The user's rows of every table, copied into a database of the same schema and back. The file is made and upgraded by the school's
/// migrations, so a backup of an earlier school reads like any old database.
/// </summary>
public sealed class SqliteBackupStore(SqliteDatabase db) : IBackupStore
{
    /// <summary>
    /// Every table, with which of its rows are the user's. A new table is added here, or it is neither backed up nor restored: <c>BackupTests</c> fails until it is.
    /// The order is the one rows can be inserted in, each after what it refers to.
    /// </summary>
    public static readonly IReadOnlyList<(string Table, string Mine)> Tables =
    [
        ("flights", "user_id = $a"),
        ("attempts", "user_id = $a"),
        ("attempt_marks", "attempt_id IN (SELECT id FROM {0}attempts WHERE user_id = $a)"),
        ("replaced_grades", "attempt_id IN (SELECT id FROM {0}attempts WHERE user_id = $a)"),
        ("recording_log", "attempt_id IN (SELECT id FROM {0}attempts WHERE user_id = $a)"),
        ("log_cache", "flight_id IN (SELECT id FROM {0}flights WHERE user_id = $a)"),
        ("log_hidden", "user_id = $a"),
        ("user_settings", "user_id = $a"),
        ("user_preferences", "user_id = $a"),
        ("exam_sittings", "user_id = $a"),
        ("lessons_done", "user_id = $a"),
    ];

    /// <summary>The tables a recording has rows in, with which rows belong to the recordings whose ids are the JSON list $a. In the order of <see cref="Tables"/>.</summary>
    private static readonly IReadOnlyList<(string Table, string Theirs)> OfRecordings =
    [
        ("flights", "id IN (SELECT flight_id FROM main.attempts WHERE id IN (SELECT value FROM json_each($a)))"),
        ("attempts", "id IN (SELECT value FROM json_each($a))"),
        ("attempt_marks", "attempt_id IN (SELECT value FROM json_each($a))"),
        ("replaced_grades", "attempt_id IN (SELECT value FROM json_each($a))"),
    ];

    public void Write(string userId, string file)
    {
        if (File.Exists(file)) throw new InvalidOperationException($"{file} is there already.");

        _ = new SqliteDatabase(Path.GetDirectoryName(file)!, Path.GetFileName(file));
        SqliteConnection.ClearAllPools();
        db.WithOther(file, run =>
        {
            foreach (var (table, mine) in Tables)
            {
                var columns = string.Join(", ", db.Columns(table));
                run($"INSERT INTO other.{table} ({columns}) SELECT {columns} FROM main.{table} WHERE {mine.Replace("{0}", "main.", StringComparison.Ordinal)}", userId);
            }
        });
    }

    public void WriteRecordings(IReadOnlyList<Attempt> sittings, string file)
    {
        if (File.Exists(file)) throw new InvalidOperationException($"{file} is there already.");

        _ = new SqliteDatabase(Path.GetDirectoryName(file)!, Path.GetFileName(file));
        SqliteConnection.ClearAllPools();
        var ids = SqliteDatabase.Json(sittings.Select(s => s.Id));
        db.WithOther(file, run =>
        {
            foreach (var (table, theirs) in OfRecordings)
            {
                var columns = string.Join(", ", db.Columns(table));
                run($"INSERT INTO other.{table} ({columns}) SELECT {columns} FROM main.{table} WHERE {theirs}", ids);
            }

            foreach (var running in sittings.Where(s => s is { Status: AttemptStatus.Finished, Grade: not null, EndSimS: not null }))
            {
                run("UPDATE other.attempts SET end_sim_s = $a, finished_at = $b, status = $c, grade_json = $d, skips_json = $e, try_starts_json = $f WHERE id = $g AND status = $h",
                    running.EndSimS, SqliteDatabase.Text(running.FinishedAt ?? running.StartedAt), SqliteDatabase.Text(AttemptStatus.Finished), SqliteDatabase.Json(running.Grade),
                    SqliteDatabase.Json(running.Skips), SqliteDatabase.Json(running.TryStarts), running.Id, SqliteDatabase.Text(AttemptStatus.Recording));
            }
        });
    }

    public BackupRecords Read(string file)
    {
        SqliteDatabase backup;
        try
        {
            backup = new SqliteDatabase(Path.GetDirectoryName(file)!, Path.GetFileName(file));
            var flights = backup.Query("SELECT id FROM flights", [], r => r.GetString(0));
            var recordings = backup.Query("SELECT count(*) FROM attempts WHERE continues_id IS NULL", [], r => r.GetInt32(0))[0];
            if (backup.Query("SELECT count(DISTINCT user_id) FROM attempts", [], r => r.GetInt32(0))[0] > 1)
                throw new InvalidRequestException("This backup holds more than one student's records.");
            return new BackupRecords(flights, recordings);
        }
        catch (SqliteException e)
        {
            throw new InvalidRequestException($"The progress in this backup can't be read: {e.Message}");
        }
        catch (InvalidOperationException e) when (e.Message.Contains("newer version", StringComparison.Ordinal))
        {
            throw new InvalidRequestException("This backup was made by a newer version of the school. Update the school, then restore it.");
        }
        finally
        {
            SqliteConnection.ClearAllPools();
        }
    }

    public void Restore(string userId, string file, string? keepFlightId) => db.WithOther(file, run =>
    {
        SqliteFlightStore.Clear(run, userId, keepFlightId);
        foreach (var (table, _) in Tables)
        {
            var columns = db.Columns(table);
            var values = string.Join(", ", columns.Select(c => c == "user_id" ? "$a" : c));
            // The flight being flown right now was kept, and a backup made while it was connected holds it too.
            var verb = table == "flights" ? "INSERT OR IGNORE" : "INSERT";
            run($"{verb} INTO main.{table} ({string.Join(", ", columns)}) SELECT {values} FROM other.{table}", userId);
        }
    });
}
