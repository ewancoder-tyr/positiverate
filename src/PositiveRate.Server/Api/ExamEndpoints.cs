using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using PositiveRate.Exams;

namespace PositiveRate.Server;

public static class ExamEndpoints
{
    public static void MapExams(this IEndpointRouteBuilder api)
    {
        api.MapGet("/courses/{courseId}/exams/{examId}", (string courseId, string examId, ExamService exams, ICurrentUser user) => exams.Standing(user.UserId, courseId, examId));
        api.MapPost("/courses/{courseId}/exams/{examId}/sittings", (string courseId, string examId, ExamAnswers answers, LessonExams exams, ICurrentUser user) =>
            exams.Sit(user.UserId, courseId, examId, answers));
        api.MapGet("/exams/sittings/{sittingId}", (string sittingId, ExamService exams, ICurrentUser user) => exams.Sitting(user.UserId, sittingId));
    }
}
