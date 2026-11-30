using static PositiveRate.Server.SqliteDatabase;

namespace PositiveRate.Server;

public sealed class SqliteStudentStore(SqliteDatabase db) : IStudentStore
{
    public string? GetSettings(string userId) =>
        db.Query("SELECT settings_json FROM user_settings WHERE user_id = $a", [userId], r => r.GetString(0)).FirstOrDefault();

    public void SaveSettings(string userId, string settingsJson) =>
        db.Execute("INSERT INTO user_settings (user_id, settings_json) VALUES ($a, $b) ON CONFLICT (user_id) DO UPDATE SET settings_json = $b", userId, settingsJson);

    public string? GetPreferences(string userId) =>
        db.Query("SELECT preferences_json FROM user_preferences WHERE user_id = $a", [userId], r => r.GetString(0)).FirstOrDefault();

    public void SavePreferences(string userId, string preferencesJson) =>
        db.Execute("INSERT INTO user_preferences (user_id, preferences_json) VALUES ($a, $b) ON CONFLICT (user_id) DO UPDATE SET preferences_json = $b", userId, preferencesJson);

    public IReadOnlyDictionary<string, DateTimeOffset> DoneLessons(string userId, string courseId) =>
        db.Query("SELECT lesson_id, done_at FROM lessons_done WHERE user_id = $a AND course_id = $b", [userId, courseId], r => (Id: r.GetString(0), At: Time(r.GetString(1))))
            .ToDictionary(row => row.Id, row => row.At);

    public void MarkLessonDone(string userId, string courseId, string lessonId, DateTimeOffset doneAt) =>
        db.Execute("INSERT OR IGNORE INTO lessons_done (user_id, course_id, lesson_id, done_at) VALUES ($a, $b, $c, $d)", userId, courseId, lessonId, Text(doneAt));

    public void UnmarkLessonDone(string userId, string courseId, string lessonId) =>
        db.Execute("DELETE FROM lessons_done WHERE user_id = $a AND course_id = $b AND lesson_id = $c", userId, courseId, lessonId);
}
