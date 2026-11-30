using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace PositiveRate.Server;

/// <param name="Lines">How many lines the voice now says in the course.</param>
public sealed record VoiceInstallResult(string VoiceId, int Lines);

public static class CatalogEndpoints
{
    public static void MapCatalog(this IEndpointRouteBuilder api)
    {
        api.MapGet("/catalog", (CatalogShelf shelf, CancellationToken ct) => shelf.ReadAsync(fresh: false, ct));
        api.MapPost("/catalog/refresh", (CatalogShelf shelf, CancellationToken ct) => shelf.ReadAsync(fresh: true, ct));
        // The page names only the course: the address and the checksum are read from the catalog by the server.
        api.MapPost("/catalog/{courseId}/install", (string courseId, CatalogDownloader downloader, CancellationToken ct) => downloader.InstallAsync(courseId, ct));
        api.MapPost("/catalog/{courseId}/voices/{voiceId}/install", async (string courseId, string voiceId, CatalogVoiceDownloader downloader, CancellationToken ct) =>
            new VoiceInstallResult(voiceId, await downloader.InstallAsync(courseId, voiceId, ct)));
    }
}
