using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace PositiveRate.Server;

public static class CourseVoiceEndpoints
{
    public static void MapCourseVoice(this IEndpointRouteBuilder api)
    {
        // Lists the voices installed, those to download, and the synthetic one. A sample is one line of a voice, to choose by.
        api.MapGet("/courses/{courseId}/voices", (string courseId, CourseVoiceShelf voices) => voices.For(courseId));
        api.MapGet("/courses/{courseId}/voices/{voiceId}/sample", (string courseId, string voiceId, CourseVoiceShelf voices, HttpContext context) =>
        {
            if (voices.Sample(courseId, voiceId) is not { } file) throw new NotFoundException();

            context.Response.Headers.CacheControl = "no-cache";
            return Results.File(file, LineAudio.ContentType(file));
        });
        api.MapDelete("/courses/{courseId}/voices/{voiceId}", async (string courseId, string voiceId, CourseVoiceShelf voices, CancellationToken ct) =>
        {
            await voices.RemoveAsync(courseId, voiceId, ct);
            return Results.NoContent();
        });

        // Also read by scripts that make audio. find=true looks for Piper again; exact=true answers for the asked voice though the course has not got it yet.
        api.MapGet("/courses/{courseId}/voice", (string courseId, string? voice, bool? find, bool? exact, CourseVoice lines) => lines.Lines(courseId, voice, find == true, exact == true));
        // The body is the mp3. voice is created when the course has not got it; text must be the line exactly as it is spoken.
        api.MapPut("/courses/{courseId}/voice/line", async (string courseId, string voice, string text, HttpContext context, CourseVoice lines, CancellationToken ct) =>
        {
            if (context.Request.ContentLength > LineAudio.MaxBytes) throw new InvalidRequestException($"The file is larger than {LineAudio.MaxBytes / (1024 * 1024)} MB, the most the audio of one line may be.");
            await lines.AddAsync(courseId, voice, text, context.Request.Body, ct);
            return Results.NoContent();
        });
        api.MapDelete("/courses/{courseId}/voice/line", async (string courseId, string voice, string text, CourseVoice lines, CancellationToken ct) =>
        {
            await lines.RemoveAsync(courseId, voice, text, ct);
            return Results.NoContent();
        });
        api.MapGet("/voicing", (PiperVoicing voicing) => voicing.State);
        api.MapPost("/courses/{courseId}/voice/piper", (string courseId, PiperVoicing voicing, CancellationToken ct) => voicing.StartAsync(courseId, ct));
        api.MapDelete("/voicing", (PiperVoicing voicing) => voicing.Stop());
    }
}
