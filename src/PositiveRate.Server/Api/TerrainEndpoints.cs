using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace PositiveRate.Server;

/// <summary>
/// The sim's terrain for the replay, as map tiles. A tile the school can't make is 204 No Content, and the replay goes online for it.
/// Not 404: the replay asks for many such tiles as a matter of course, and a browser lists every 404 as an error.
/// </summary>
public static class TerrainEndpoints
{
    public static void MapTerrain(this IEndpointRouteBuilder api) =>
        api.MapGet("/terrain/{z:int}/{x:int}/{y:int}.png", (int z, int x, int y, HttpContext context, TerrainTiles tiles) =>
        {
            if (tiles.Tile(z, x, y) is not { } png)
            {
                // The square may be sent on the next flight, so a refusal is not remembered.
                context.Response.Headers.CacheControl = "no-store";
                return Results.NoContent();
            }

            // A tile is made only from whole squares, and a kept square never changes.
            context.Response.Headers.CacheControl = "public, max-age=604800";
            return Results.Bytes(png, "image/png");
        });
}
