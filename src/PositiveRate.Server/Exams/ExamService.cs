using PositiveRate.Exams;

namespace PositiveRate.Server;

public sealed record SittingSummary(string Id, DateTimeOffset TakenAt, int Version, int Correct, int Total, int Percent, bool Passed, double? Seconds = null);

/// <summary>An exam as a student meets it. Sittings are latest first.</summary>
public sealed record ExamStanding(ExamPaper Paper, bool Passed, IReadOnlyList<SittingSummary> Sittings);

public sealed record SittingDetail(string Id, DateTimeOffset TakenAt, ExamResult Result);

/// <summary>
/// Knows exams and students only.
/// What a pass opens is decided by whoever asked for the sitting (see <see cref="LessonExams"/>).
/// </summary>
public sealed class ExamService(CourseLibrary library, IExamStore store, TimeProvider time)
{
    public ExamStanding Standing(string userId, string courseId, string examId)
    {
        var exam = Exam(courseId, examId);
        var sittings = store.Sittings(userId, courseId, exam.Id);
        return new ExamStanding(ExamPaper.Of(exam), sittings.Any(s => s.Result.Passed), [.. sittings.Select(Summary)]);
    }

    /// <summary>The sitting is kept, passed or not.</summary>
    /// <exception cref="ConflictException">The exam has changed since the student opened it.</exception>
    /// <exception cref="InvalidRequestException">The answers name a question or an option the exam doesn't have.</exception>
    public SittingDetail Sit(string userId, string courseId, string examId, ExamAnswers answers)
    {
        var exam = Exam(courseId, examId);
        if (answers.Version != exam.Version) throw new ConflictException("The exam has changed since you opened it. Start it again.");

        ExamResult result;
        try
        {
            result = ExamGrader.Grade(exam, answers);
        }
        catch (ExamAnswersException e)
        {
            throw new InvalidRequestException(e.Message);
        }

        var sitting = new ExamSitting(Guid.NewGuid().ToString("N"), userId, courseId, time.GetUtcNow(), result);
        store.AddSitting(sitting);
        return Detail(sitting);
    }

    /// <summary>Someone else's sitting is reported exactly like one that doesn't exist.</summary>
    public SittingDetail Sitting(string userId, string sittingId) =>
        store.FindSitting(sittingId) is { } sitting && sitting.UserId == userId ? Detail(sitting) : throw new NotFoundException();

    private Exam Exam(string courseId, string examId) => library.Require(courseId).FindExam(examId) ?? throw new NotFoundException();

    private static SittingDetail Detail(ExamSitting sitting) => new(sitting.Id, sitting.TakenAt, sitting.Result);

    private static SittingSummary Summary(ExamSitting sitting) =>
        new(sitting.Id, sitting.TakenAt, sitting.Result.Version, sitting.Result.Correct, sitting.Result.Total, sitting.Result.Percent, sitting.Result.Passed, sitting.Result.Seconds);
}
