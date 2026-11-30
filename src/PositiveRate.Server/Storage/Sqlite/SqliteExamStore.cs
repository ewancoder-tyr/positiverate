using PositiveRate.Exams;
using static PositiveRate.Server.SqliteDatabase;

namespace PositiveRate.Server;

public sealed class SqliteExamStore(SqliteDatabase db) : IExamStore
{
    private const string Columns = "id, user_id, course_id, taken_at, result_json";

    public void AddSitting(ExamSitting sitting) =>
        db.Execute("INSERT INTO exam_sittings (id, user_id, course_id, exam_id, taken_at, passed, result_json) VALUES ($a, $b, $c, $d, $e, $f, $g)",
            sitting.Id, sitting.UserId, sitting.CourseId, sitting.Result.ExamId, Text(sitting.TakenAt), sitting.Result.Passed ? 1 : 0, Json(sitting.Result));

    public IReadOnlyList<ExamSitting> Sittings(string userId, string courseId, string examId) =>
        db.Query($"SELECT {Columns} FROM exam_sittings WHERE user_id = $a AND course_id = $b AND exam_id = $c ORDER BY taken_at DESC", [userId, courseId, examId], Read);

    public ExamSitting? FindSitting(string id) =>
        db.Query($"SELECT {Columns} FROM exam_sittings WHERE id = $a", [id], Read).FirstOrDefault();

    private static ExamSitting Read(Microsoft.Data.Sqlite.SqliteDataReader r) =>
        new(r.GetString(0), r.GetString(1), r.GetString(2), Time(r.GetString(3)), FromJson<ExamResult>(r.GetString(4)));
}
