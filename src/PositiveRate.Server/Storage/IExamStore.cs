using PositiveRate.Exams;

namespace PositiveRate.Server;

/// <summary>One handing in of an exam, with the graded result as it was then.</summary>
public sealed record ExamSitting(string Id, string UserId, string CourseId, DateTimeOffset TakenAt, ExamResult Result);

/// <summary>A sitting is never changed: a retake is another sitting.</summary>
public interface IExamStore
{
    void AddSitting(ExamSitting sitting);

    /// <summary>Latest first.</summary>
    IReadOnlyList<ExamSitting> Sittings(string userId, string courseId, string examId);

    ExamSitting? FindSitting(string id);
}
