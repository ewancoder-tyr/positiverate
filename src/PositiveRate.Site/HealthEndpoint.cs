using System.Reflection;

namespace PositiveRate.Site;

public sealed record Health(string Status, string Version);

public static class HealthEndpoint
{
    /// <summary>From <c>InformationalVersion</c>, as the build was told it.</summary>
    public static string Version { get; } =
        typeof(HealthEndpoint).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    public static void MapHealth(this WebApplication app)
    {
        app.MapGet("/api/health", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = CacheHeaders.Never;
            return new Health("ok", Version);
        });

        // An address under /api that is no endpoint is missing, and never a page of the website.
        app.Map("/api/{**rest}", () => Results.NotFound());
    }
}
