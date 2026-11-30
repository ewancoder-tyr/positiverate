using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using PositiveRate.Grader;

namespace PositiveRate.Server;

public static class AttemptEndpoints
{
    public static void MapAttempts(this IEndpointRouteBuilder api)
    {
        var attempt = api.MapGroup("/attempts/{id}");
        attempt.MapPost("/finish", (string id, AttemptService attempts, ICurrentUser user) => Done(() => attempts.Finish(user.UserId, id)));
        attempt.MapPost("/discard", (string id, AttemptService attempts, ICurrentUser user) => Done(() => attempts.Discard(user.UserId, id)));
        attempt.MapPost("/resume", (string id, ResumeRequest request, AttemptService attempts, ICurrentUser user) =>
            new IdResponse(attempts.Resume(user.UserId, id, request).Id));
        attempt.MapPost("/new-try", (string id, NewTryRequest? request, AttemptService attempts, ICurrentUser user) => Done(() => attempts.NewTry(user.UserId, id, request?.PartId)));
        attempt.MapPost("/auto-end", (string id, AutoEndRequest request, AttemptService attempts, ICurrentUser user) =>
            Done(() => attempts.SetAutoEnd(user.UserId, id, request.Enabled)));
        attempt.MapPost("/help", (string id, HelpRequest request, AttemptService attempts, ICurrentUser user) =>
            Done(() => attempts.SetHelp(user.UserId, id, request.Enabled)));
        attempt.MapPost("/skip-step", (string id, SkipStepRequest request, AttemptService attempts, ICurrentUser user) =>
            Done(() => attempts.SkipStep(user.UserId, id, request.TaskId, request.StepId)));
        attempt.MapPost("/regrade", (string id, AttemptService attempts, ICurrentUser user) => Done(() => attempts.Regrade(user.UserId, id)));

        attempt.MapDelete("", (string id, AttemptService attempts, ICurrentUser user) => Done(() => attempts.Delete(user.UserId, id)));
        attempt.MapGet("", (string id, DebriefService debriefs, ICurrentUser user) => debriefs.Detail(user.UserId, id));
        attempt.MapGet("/series", (string id, string field, DebriefService debriefs, ICurrentUser user) => debriefs.Series(user.UserId, id, field));
        attempt.MapGet("/replay", (string id, DebriefService debriefs, ICurrentUser user) => debriefs.Replay(user.UserId, id));
        attempt.MapPut("/marks", (string id, Mark mark, DebriefService debriefs, ICurrentUser user) => debriefs.SetMark(user.UserId, id, mark));
    }

    private static IResult Done(Action action)
    {
        action();
        return Results.NoContent();
    }
}
