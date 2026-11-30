using Microsoft.Data.Sqlite;
using PositiveRate.Grader;
using static PositiveRate.Server.SqliteDatabase;

namespace PositiveRate.Server;

public sealed class SqliteAttemptStore : IAttemptStore
{
    private const string Columns = "id, user_id, flight_id, exercise_id, start_sim_s, end_sim_s, started_at, finished_at, status, grade_json, skips_json, try_starts_json, continues_id, course_id";

    private readonly SqliteDatabase _db;

    public SqliteAttemptStore(SqliteDatabase db)
    {
        _db = db;
        // A recording still open from the last run was cut off when the server stopped.
        db.Execute("UPDATE attempts SET status = $a WHERE status = $b", Text(AttemptStatus.Abandoned), Text(AttemptStatus.Recording));
    }

    public void AddAttempt(Attempt attempt) =>
        _db.Execute("INSERT INTO attempts (id, user_id, flight_id, exercise_id, start_sim_s, started_at, status, continues_id, course_id) VALUES ($a, $b, $c, $d, $e, $f, $g, $h, $i)",
            attempt.Id, attempt.UserId, attempt.FlightId, attempt.ExerciseId, attempt.StartSimS, Text(attempt.StartedAt), Text(attempt.Status), attempt.ContinuesId, attempt.CourseId);

    public void FinishAttempt(string id, double endSimS, DateTimeOffset finishedAt, GradeResult grade, IReadOnlyList<StepSkip> skips, IReadOnlyList<TryStart> tryStarts) =>
        _db.Execute("UPDATE attempts SET end_sim_s = $a, finished_at = $b, status = $c, grade_json = $d, skips_json = $e, try_starts_json = $f WHERE id = $g",
            endSimS, Text(finishedAt), Text(AttemptStatus.Finished), Json(grade), Json(skips), Json(tryStarts), id);

    public void DiscardAttempt(string id) => _db.Execute("DELETE FROM attempts WHERE id = $a AND status = $b", id, Text(AttemptStatus.Recording));

    public void DeleteAttempt(string id) => _db.Execute("DELETE FROM attempts WHERE id = $a", id);

    public void ReplaceGrade(string id, GradeResult grade, DateTimeOffset replacedAt) => _db.InTransaction(run =>
    {
        run("INSERT INTO replaced_grades (attempt_id, replaced_at, grade_json) SELECT id, $a, grade_json FROM attempts WHERE id = $b AND grade_json IS NOT NULL", Text(replacedAt), id);
        run("UPDATE attempts SET grade_json = $a WHERE id = $b", Json(grade), id);
    });

    public Attempt? GetAttempt(string id) => Attempts("WHERE id = $a", id).FirstOrDefault();

    public IReadOnlyList<Attempt> ListFinishedAttempts(string userId) =>
        Attempts("WHERE user_id = $a AND status = $b ORDER BY started_at DESC", userId, Text(AttemptStatus.Finished));

    public IReadOnlyList<Attempt> ListFinishedAttempts(string userId, string courseId, string? exerciseId = null) =>
        exerciseId is null
            ? Attempts("WHERE user_id = $a AND status = $b AND course_id = $c ORDER BY started_at DESC", userId, Text(AttemptStatus.Finished), courseId)
            : Attempts("WHERE user_id = $a AND status = $b AND course_id = $c AND exercise_id = $d ORDER BY started_at DESC", userId, Text(AttemptStatus.Finished), courseId, exerciseId);

    public void SetMark(string attemptId, Mark mark) =>
        _db.Execute("""
            INSERT INTO attempt_marks (attempt_id, kind, try, task_id, item_id, value) VALUES ($a, $b, $c, $d, $e, $f)
            ON CONFLICT (attempt_id, kind, try, task_id, item_id) DO UPDATE SET value = $f
            """, attemptId, Text(mark.Kind), mark.Try, mark.TaskId, mark.ItemId, mark.Value ? 1 : 0);

    public void RemoveMark(string attemptId, Mark mark) =>
        _db.Execute("DELETE FROM attempt_marks WHERE attempt_id = $a AND kind = $b AND try = $c AND task_id = $d AND item_id = $e",
            attemptId, Text(mark.Kind), mark.Try, mark.TaskId, mark.ItemId);

    private List<Attempt> Attempts(string where, params object?[] args) =>
        _db.Query($"SELECT {Columns} FROM attempts {where}", args, Read).Select(a => a with { Marks = MarksOf(a.Id) }).ToList();

    private static Attempt Read(SqliteDataReader r) => new()
    {
        Id = r.GetString(0),
        UserId = r.GetString(1),
        FlightId = r.GetString(2),
        ExerciseId = r.GetString(3),
        StartSimS = r.GetDouble(4),
        EndSimS = r.IsDBNull(5) ? null : r.GetDouble(5),
        StartedAt = Time(r.GetString(6)),
        FinishedAt = TextOrNull(r, 7) is { } finished ? Time(finished) : null,
        Status = Enum<AttemptStatus>(r.GetString(8)),
        Grade = TextOrNull(r, 9) is { } grade ? FromJson<GradeResult>(grade) : null,
        Skips = FromJson<List<StepSkip>>(r.GetString(10)),
        TryStarts = FromJson<List<TryStart>>(r.GetString(11)),
        ContinuesId = TextOrNull(r, 12),
        CourseId = r.GetString(13),
    };

    private List<Mark> MarksOf(string attemptId) =>
        _db.Query("SELECT kind, try, task_id, item_id, value FROM attempt_marks WHERE attempt_id = $a ORDER BY rowid", [attemptId],
            r => new Mark(Enum<MarkKind>(r.GetString(0)), r.GetInt32(1), r.GetString(2), r.GetString(3), r.GetInt64(4) != 0));
}
