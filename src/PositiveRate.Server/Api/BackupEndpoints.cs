using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;

namespace PositiveRate.Server;

public static class BackupEndpoints
{
    public static void MapBackup(this IEndpointRouteBuilder api)
    {
        api.MapGet("/backup", (StudentBackup backup, ICurrentUser user) => backup.Sizes(user.UserId));
        // Without replays the telemetry stays out: almost all of the size.
        api.MapGet("/backup/file", (bool? replays, StudentBackup backup, ICurrentUser user) =>
        {
            var file = backup.Export(user.UserId, replays != false);
            return Results.File(file.Archive, "application/zip", file.FileName);
        });
        // With its replays a backup is as large as the student's flights, so the body has no size limit.
        api.MapPost("/backup", async (HttpContext context, StudentBackup backup, ICurrentUser user, CancellationToken ct) =>
        {
            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = null;
            return await backup.RestoreAsync(user.UserId, context.Request.Body, ct);
        });
    }
}
