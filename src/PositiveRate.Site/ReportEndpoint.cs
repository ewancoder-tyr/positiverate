using Microsoft.AspNetCore.Http.Features;

namespace PositiveRate.Site;

/// <summary>What a school is told when its report was kept: the name it was kept under.</summary>
public sealed record ReportKept(string Id);

/// <summary>
/// <c>POST /api/reports</c>: a school sends a problem report, a zip, as the body. There is no account, so anyone can call it:
/// the limits are per report, per address an hour, and for the whole inbox (<see cref="ReportInbox"/>).
/// </summary>
public static class ReportEndpoint
{
    public const string Address = "/api/reports";

    public static void MapReports(this WebApplication app, SiteOptions options)
    {
        var time = app.Services.GetService<TimeProvider>() ?? TimeProvider.System;
        var inbox = new ReportInbox(options, time);
        var perAddress = new ReportsPerAddress(options.ReportsPerHour, time);

        app.MapPost(Address, async (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = CacheHeaders.Never;
            if (!perAddress.Allows(Caller(context))) return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            if (context.Request.ContentLength > options.ReportMaxBytes) return Results.StatusCode(StatusCodes.Status413PayloadTooLarge);
            if (context.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit) limit.MaxRequestBodySize = options.ReportMaxBytes;

            try
            {
                var taken = await inbox.TakeAsync(context.Request.Body, context.RequestAborted);
                return taken.Refusal switch
                {
                    null => Results.Ok(new ReportKept(taken.Id!)),
                    ReportRefusal.TooLarge => Results.StatusCode(StatusCodes.Status413PayloadTooLarge),
                    ReportRefusal.Full => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
                    _ => Results.BadRequest(),
                };
            }
            catch (BadHttpRequestException e)
            {
                // The host's own limit on a body, met when the sender did not say how long it is.
                return Results.StatusCode(e.StatusCode);
            }
        });
    }

    /// <summary>
    /// The address the report came from. The site is reached only through its reverse proxy, which adds the caller's address
    /// as the last one of <c>X-Forwarded-For</c>; anything before it was written by the caller and is not believed.
    /// </summary>
    private static string Caller(HttpContext context) =>
        context.Request.Headers["X-Forwarded-For"].ToString().Split(',')[^1].Trim() is { Length: > 0 } forwarded
            ? forwarded
            : context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
