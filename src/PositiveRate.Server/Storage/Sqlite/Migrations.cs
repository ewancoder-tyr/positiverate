using System.Globalization;
using Microsoft.Data.Sqlite;

namespace PositiveRate.Server;

/// <summary>
/// The database schema as a list of steps. A database remembers how many it has had, and gets the rest when the school starts.
/// To change the schema, add a step at the end. Never edit one that has been released: existing databases have already run it.
/// </summary>
internal static class Migrations
{
    private static readonly string[] Steps =
    [
        """
        CREATE TABLE flights (
          id TEXT PRIMARY KEY, user_id TEXT NOT NULL, aircraft TEXT, source TEXT NOT NULL,
          started_at TEXT NOT NULL, ended_at TEXT);
        CREATE TABLE attempts (
          id TEXT PRIMARY KEY, user_id TEXT NOT NULL, flight_id TEXT NOT NULL REFERENCES flights(id),
          exercise_id TEXT NOT NULL, start_sim_s REAL NOT NULL, end_sim_s REAL,
          started_at TEXT NOT NULL, finished_at TEXT, status TEXT NOT NULL,
          grade_json TEXT, skips_json TEXT NOT NULL DEFAULT '[]', try_starts_json TEXT NOT NULL DEFAULT '[]');
        CREATE INDEX attempts_by_exercise ON attempts(user_id, exercise_id, started_at);
        CREATE TABLE attempt_marks (
          attempt_id TEXT NOT NULL REFERENCES attempts(id) ON DELETE CASCADE,
          kind TEXT NOT NULL, try INTEGER NOT NULL, task_id TEXT NOT NULL, item_id TEXT NOT NULL, value INTEGER NOT NULL,
          PRIMARY KEY (attempt_id, kind, try, task_id, item_id));
        CREATE TABLE replaced_grades (
          attempt_id TEXT NOT NULL REFERENCES attempts(id) ON DELETE CASCADE,
          replaced_at TEXT NOT NULL, grade_json TEXT NOT NULL);
        CREATE TABLE log_cache (flight_id TEXT PRIMARY KEY, version INTEGER NOT NULL, entries_json TEXT NOT NULL);
        CREATE TABLE log_hidden (user_id TEXT NOT NULL, entry_id TEXT NOT NULL, PRIMARY KEY (user_id, entry_id));
        CREATE TABLE user_settings (user_id TEXT PRIMARY KEY, settings_json TEXT NOT NULL);
        """,
        """
        CREATE TABLE lessons_done (user_id TEXT NOT NULL, lesson_id TEXT NOT NULL, done_at TEXT NOT NULL, PRIMARY KEY (user_id, lesson_id));
        CREATE TABLE user_preferences (user_id TEXT PRIMARY KEY, preferences_json TEXT NOT NULL);
        """,
        // Try starts stored before they named a part can't be read: they are dropped.
        """
        UPDATE attempts SET try_starts_json = '[]';
        """,
        // A recording can carry on from an earlier one.
        """
        ALTER TABLE attempts ADD COLUMN continues_id TEXT;
        """,
        """
        CREATE TABLE exam_sittings (
          id TEXT PRIMARY KEY, user_id TEXT NOT NULL, exam_id TEXT NOT NULL, taken_at TEXT NOT NULL,
          passed INTEGER NOT NULL, result_json TEXT NOT NULL);
        CREATE INDEX exam_sittings_by_exam ON exam_sittings(user_id, exam_id, taken_at);
        """,
        // Everything a student does belongs to a course. Rows from before courses existed belong to the first one.
        """
        ALTER TABLE attempts ADD COLUMN course_id TEXT NOT NULL DEFAULT '';
        UPDATE attempts SET course_id = 'positive-rate-ppl';
        DROP INDEX attempts_by_exercise;
        CREATE INDEX attempts_by_exercise ON attempts(user_id, course_id, exercise_id, started_at);
        ALTER TABLE exam_sittings ADD COLUMN course_id TEXT NOT NULL DEFAULT '';
        UPDATE exam_sittings SET course_id = 'positive-rate-ppl';
        DROP INDEX exam_sittings_by_exam;
        CREATE INDEX exam_sittings_by_exam ON exam_sittings(user_id, course_id, exam_id, taken_at);
        ALTER TABLE lessons_done RENAME TO lessons_done_before;
        CREATE TABLE lessons_done (
          user_id TEXT NOT NULL, course_id TEXT NOT NULL, lesson_id TEXT NOT NULL, done_at TEXT NOT NULL,
          PRIMARY KEY (user_id, course_id, lesson_id));
        INSERT INTO lessons_done (user_id, course_id, lesson_id, done_at) SELECT user_id, 'positive-rate-ppl', lesson_id, done_at FROM lessons_done_before;
        DROP TABLE lessons_done_before;
        """,
        // The logbook line worked out for each recording, kept as log_cache keeps a whole flight's.
        """
        CREATE TABLE recording_log (
          attempt_id TEXT PRIMARY KEY REFERENCES attempts(id) ON DELETE CASCADE, version INTEGER NOT NULL, stretch_json TEXT NOT NULL);
        """,
    ];

    /// <summary>Brings the database up to date. An existing database is copied aside first, so a failed upgrade loses nothing.</summary>
    public static void Apply(SqliteConnection connection, string databaseFile)
    {
        var applied = Version(connection);
        if (applied > Steps.Length)
            throw new InvalidOperationException($"{databaseFile} was written by a newer version of the school. Update the school, or point it at a different data folder.");
        if (applied == Steps.Length) return;

        if (applied > 0) File.Copy(databaseFile, $"{databaseFile}.before-step-{applied + 1}", overwrite: true);

        for (var step = applied; step < Steps.Length; step++)
        {
            using var transaction = connection.BeginTransaction();
            using var command = connection.CreateCommand();
            command.Transaction = transaction;
            // PRAGMA takes no parameters. The value is a loop counter, not input.
            command.CommandText = Steps[step] + $"PRAGMA user_version = {(step + 1).ToString(CultureInfo.InvariantCulture)};";
            command.ExecuteNonQuery();
            transaction.Commit();
        }
    }

    private static int Version(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "PRAGMA user_version";
        return Convert.ToInt32(command.ExecuteScalar(), CultureInfo.InvariantCulture);
    }
}
