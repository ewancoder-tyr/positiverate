using PositiveRate.Exams;

namespace PositiveRate.Server;

/// <summary>Where the school meets the exams: a lesson that names an exam is done when that exam is passed, or when the student marks it done like any lesson.</summary>
public sealed class LessonExams(ExamService exams, StudentService student, CourseLibrary library)
{
    /// <summary>A pass marks the lesson the exam belongs to as done, at the time of the sitting.</summary>
    public SittingDetail Sit(string userId, string courseId, string examId, ExamAnswers answers)
    {
        var sitting = exams.Sit(userId, courseId, examId, answers);
        if (!sitting.Result.Passed) return sitting;

        foreach (var lesson in library.Require(courseId).Curriculum.Lessons.Where(l => l.Exam == examId)) student.Complete(userId, courseId, lesson.Id, sitting.TakenAt);
        return sitting;
    }
}
