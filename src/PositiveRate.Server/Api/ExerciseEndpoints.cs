using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PositiveRate.Grader;

namespace PositiveRate.Server;

public static class ExerciseEndpoints
{
    public static void MapExercises(this IEndpointRouteBuilder api)
    {
        api.MapGet("/engine", (EngineDescription engine) => engine.Info);
        api.MapGet("/courses", (CourseShelf shelf, ICurrentUser user) => shelf.For(user.UserId));

        var course = api.MapGroup("/courses/{courseId}");
        course.MapGet("/syllabus", (string courseId, CourseShelf shelf) => Results.Json(shelf.Syllabus(courseId), SyllabusJson.Options));
        // A course's picture is someone else's content: it is served sandboxed and only as a picture, so a browser sent straight to it runs nothing.
        course.MapGet("/images/{name}", (string courseId, string name, CourseLibrary library, HttpContext context) =>
        {
            var file = library.Require(courseId).Picture(name) ?? throw new NotFoundException();
            context.Response.Headers["Content-Security-Policy"] = "sandbox; default-src 'none'; style-src 'unsafe-inline'";
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            return Results.File(file, CourseFiles.TypeOf(name));
        });
        course.MapGet("/practice", (string courseId, PracticeService practice, ICurrentUser user) => practice.Standing(user.UserId, courseId));
        course.MapGet("/mastery", (string courseId, MasteryService mastery, ICurrentUser user) => mastery.Of(user.UserId, courseId));
        course.MapPut("/lessons/{lessonId}", (string courseId, string lessonId, LessonDoneRequest request, StudentService student, ICurrentUser user) =>
            student.SetDone(user.UserId, courseId, lessonId, request));

        var exercise = course.MapGroup("/exercises/{exerciseId}");
        exercise.MapPost("/attempts", (string courseId, string exerciseId, StartAttemptRequest? request, AttemptService attempts, ICurrentUser user) =>
            new IdResponse(attempts.Start(user.UserId, courseId, exerciseId, request ?? new StartAttemptRequest()).Id));
        exercise.MapGet("/attempts", (string courseId, string exerciseId, ComparisonService comparison, ICurrentUser user) => comparison.Summaries(user.UserId, courseId, exerciseId));
        exercise.MapGet("/compare", (string courseId, string exerciseId, ComparisonService comparison, ICurrentUser user) => comparison.Compare(user.UserId, courseId, exerciseId));
        exercise.MapPost("/setup", async (string courseId, string exerciseId, string? part, AttemptService attempts, ICurrentUser user) =>
        {
            await attempts.SetUpAsync(user.UserId, courseId, exerciseId, part);
            return Results.NoContent();
        });
        exercise.MapPost("/weather", async (string courseId, string exerciseId, string? part, AttemptService attempts, ICurrentUser user) =>
        {
            await attempts.SetWeatherAsync(user.UserId, courseId, exerciseId, part);
            return Results.NoContent();
        });
        exercise.MapPost("/start-place", async (string courseId, string exerciseId, StartPlaceRequest request, AttemptService attempts, ICurrentUser user) =>
        {
            await attempts.StartAtPlaceAsync(user.UserId, courseId, exerciseId, request.Confirmed);
            return Results.NoContent();
        });
    }
}
