using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;

namespace PositiveRate.Server;

/// <summary>
/// Keeps other web sites out of the school. A page the student has open elsewhere can make their browser send requests here,
/// and without login nothing else would stop it from ending a recording or repositioning the aircraft.
/// Browsers name the page a request comes from, so one that changes something is refused unless it comes from the school's own pages.
/// Requests without an origin, such as the connector's and command-line tools', pass.
/// Which host names the school answers to at all is decided by <see cref="NetworkHosts"/>.
/// </summary>
public static class SameOriginGuard
{
    public static void UseSameOriginGuard(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        if (ChangesSomething(context.Request.Method) && ComesFromAnotherSite(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new ErrorResponse("This request came from another web site."));
            return;
        }

        // Another site could also show the school's own page inside its page and have a click land on a button here.
        // The school's pages are shown by the school alone.
        context.Response.Headers.XFrameOptions = "SAMEORIGIN";
        context.Response.Headers.ContentSecurityPolicy = "frame-ancestors 'self'";
        await next(context);
    });

    internal static bool ChangesSomething(string method) =>
        !HttpMethods.IsGet(method) && !HttpMethods.IsHead(method) && !HttpMethods.IsOptions(method);

    internal static bool ComesFromAnotherSite(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        if (origin.Length == 0) return false;

        return !Uri.TryCreate(origin, UriKind.Absolute, out var from)
            || !string.Equals(from.Authority, request.Host.Value, StringComparison.OrdinalIgnoreCase);
    }
}
