using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Net.Http.Headers;

namespace PositiveRate.Server;

public static class SchoolEndpoints
{
    private const string ClearConfirmation = "DELETE";

    /// <summary>Says where a line's audio came from (<see cref="SoundKinds"/>, with the pack or the other course after a colon).</summary>
    public const string SourceHeader = "X-Speech-Source";

    public static void MapSchool(this IEndpointRouteBuilder api)
    {
        api.MapGet("/profile", (ProfileService profiles, ICurrentUser user) => profiles.Get(user.UserId));
        api.MapPut("/profile", (ProfileSettings settings, ProfileService profiles, ICurrentUser user) => profiles.Save(user.UserId, settings));
        api.MapPost("/profile/reset", (ProfileService profiles, ICurrentUser user) => profiles.Reset(user.UserId));

        api.MapGet("/logbook", (LogbookService logbook, ICurrentUser user) => logbook.Build(user.UserId));
        api.MapPost("/logbook/{entryId}/hidden", (string entryId, HiddenRequest request, LogbookService logbook, ICurrentUser user) =>
        {
            logbook.SetHidden(user.UserId, entryId, request.Hidden);
            return Results.NoContent();
        });

        api.MapGet("/speech", Speech);
        api.MapGet("/speech/voices", (string? course, SpeechService speech) => speech.Choices(course));
        api.MapGet("/speech/lines", (CourseLibrary library) => library.Prompts.Order(StringComparer.Ordinal));
        api.MapPost("/data/clear", (ClearDataRequest request, StudentData data, ICurrentUser user) =>
            request.Confirm == ClearConfirmation ? data.Clear(user.UserId) : throw new InvalidRequestException("Not confirmed."));
    }

    /// <summary>
    /// The audio of one line. course is the course being flown, or the course of the page that asks: its voice is heard first.
    /// A line's audio can be added or removed, so the answer is revalidated every time it is played, by a tag that names the file itself:
    /// a browser never plays what a line sounded like before.
    /// </summary>
    private static async Task<IResult> Speech(string text, string? voice, string? course, HttpContext context, SpeechService speech, CourseLibrary library, CancellationToken ct)
    {
        if (!library.IsPrompt(text)) throw new NotFoundException();
        if (await speech.SoundAsync(text, speech.VoiceFor(course, voice), course, ct) is not { } sound) throw new NotFoundException();

        var file = new FileInfo(sound.File);
        var tag = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{file.FullName}|{file.Length}|{file.LastWriteTimeUtc.Ticks}")))[..16];
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.Headers[SourceHeader] = sound.Source.From is { } from ? $"{sound.Source.Kind}:{from}" : sound.Source.Kind;
        return Results.File(sound.File, LineAudio.ContentType(sound.File), entityTag: new EntityTagHeaderValue($"\"{tag}\""));
    }
}
