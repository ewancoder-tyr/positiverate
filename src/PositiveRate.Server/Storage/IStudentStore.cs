namespace PositiveRate.Server;

public interface IStudentStore
{
    string? GetSettings(string userId);
    void SaveSettings(string userId, string settingsJson);

    string? GetPreferences(string userId);
    void SavePreferences(string userId, string preferencesJson);

    /// <summary>Lesson id to when it was marked done.</summary>
    IReadOnlyDictionary<string, DateTimeOffset> DoneLessons(string userId, string courseId);

    /// <summary>A lesson already done keeps its date.</summary>
    void MarkLessonDone(string userId, string courseId, string lessonId, DateTimeOffset doneAt);
    void UnmarkLessonDone(string userId, string courseId, string lessonId);
}
