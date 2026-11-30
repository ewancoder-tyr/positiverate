using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace PositiveRate.Authoring;

public sealed record StartingCourse(string Id, string Title, int Version);

public sealed record AuthoringState(HostAbilities Abilities, IReadOnlyList<DraftSummary> Drafts, IReadOnlyList<StartingCourse> Courses);

public sealed record StartedDraft(string Id);

public sealed record PublishedDraft(int Version);

/// <param name="Path">The file the undo or redo changed. Null when there was nothing to do.</param>
public sealed record HistoryStep(string? Path, DraftDetail Draft);

/// <param name="Values">What the aircraft reads now, by telemetry field. Null when no sim is connected.</param>
public sealed record SimReadings(IReadOnlyDictionary<string, double>? Values);

/// <summary>The shape every error of a school has.</summary>
public sealed record AuthoringError(string Error);

/// <summary>Each endpoint reads the request, calls one service, and returns its answer.</summary>
public static class AuthoringEndpoints
{
    /// <summary>The one line by which a host mounts the constructor, under <c>/authoring</c>.</summary>
    public static void MapAuthoring(this IEndpointRouteBuilder api)
    {
        var authoring = api.MapGroup("/authoring").AddEndpointFilter(async (context, next) =>
        {
            try
            {
                return await next(context);
            }
            catch (AuthoringException e)
            {
                return Results.Json(new AuthoringError(e.Message), statusCode: e.StatusCode);
            }
        });

        authoring.MapGet("", (Drafts drafts, IAuthoringHost host) =>
            new AuthoringState(host.Abilities, drafts.All(), [.. host.Courses().Select(c => new StartingCourse(c.Id, c.Title, c.Version))]));
        authoring.MapGet("/presets", (Presets presets) => presets.All);
        authoring.MapPost("/presets/{id}", (string id, ApplyPresetRequest request, Presets presets) => presets.Apply(id, request.Inputs));
        authoring.MapPost("/drafts", (StartDraftRequest request, DraftCreator creator) => new StartedDraft(creator.Start(request)));
        authoring.MapGet("/drafts/{id}", (string id, Drafts drafts) => drafts.Get(id));
        authoring.MapDelete("/drafts/{id}", (string id, Drafts drafts) =>
        {
            drafts.Delete(id);
            return Results.NoContent();
        });
        authoring.MapPost("/drafts/{id}/try", async (string id, DraftTrial trial, CancellationToken ct) =>
        {
            await trial.TryAsync(id, ct);
            return Results.NoContent();
        });
        authoring.MapPost("/drafts/{id}/publish", async (string id, DraftTrial trial, CancellationToken ct) => new PublishedDraft(await trial.PublishAsync(id, ct)));
        authoring.MapGet("/drafts/{id}/files", (string id, DraftFiles files) => files.All(id));
        // The path of the file is a query parameter, since it holds a slash: ?path=lessons/takeoff.json
        authoring.MapGet("/drafts/{id}/file", (string id, string path, DraftFiles files) => files.Read(id, path));
        authoring.MapPut("/drafts/{id}/file", (string id, string path, SaveFileRequest request, DraftFiles files, Drafts drafts) =>
        {
            files.Write(id, path, request.Text);
            // What a school says of the course now, so a save is answered with its consequence.
            return drafts.Get(id);
        });
        authoring.MapDelete("/drafts/{id}/file", (string id, string path, DraftFiles files, Drafts drafts) =>
        {
            files.Delete(id, path);
            return drafts.Get(id);
        });
        authoring.MapGet("/drafts/{id}/lessons", (string id, DraftLessons lessons) => lessons.All(id));
        authoring.MapPost("/drafts/{id}/lessons", (string id, AddLessonRequest request, DraftLessons lessons, Drafts drafts) =>
        {
            lessons.Add(id, request);
            return drafts.Get(id);
        });
        authoring.MapDelete("/drafts/{id}/lessons/{lesson}", (string id, string lesson, DraftLessons lessons, Drafts drafts) =>
        {
            lessons.Remove(id, lesson);
            return drafts.Get(id);
        });
        // Each answers with the course as it is now, which names the file an undo or a redo would touch next.
        authoring.MapPost("/drafts/{id}/undo", (string id, DraftFiles files, Drafts drafts) => new HistoryStep(files.Undo(id), drafts.Get(id)));
        authoring.MapPost("/drafts/{id}/redo", (string id, DraftFiles files, Drafts drafts) => new HistoryStep(files.Redo(id), drafts.Get(id)));
        authoring.MapGet("/drafts/{id}/recordings", (string id, string exercise, DraftRegrade regrade) => regrade.Recordings(id, exercise));
        authoring.MapPost("/drafts/{id}/regrade", (string id, string exercise, string recording, DraftRegrade regrade) => regrade.Regrade(id, exercise, recording));
        // What the aircraft reads now, for a host with a sim. No sim connected is an answer, not an error.
        authoring.MapGet("/readings", (IAuthoringHost host) => new SimReadings(host.Abilities.CaptureFromSim ? host.Readings() : null));
        authoring.MapGet("/drafts/{id}/archive", (string id, DraftArchive archive) => Results.File(archive.Of(id), "application/zip", $"{id}.zip"));
    }
}
