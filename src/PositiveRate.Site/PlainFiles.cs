using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;

namespace PositiveRate.Site;

/// <summary>
/// A folder served as plain files under one address, filled from outside while the host runs. A name that starts with a dot
/// is never served, at any depth, and what the folder does not hold is missing, never a page of the website.
/// </summary>
public static class PlainFiles
{
    /// <param name="cacheFor">The <c>Cache-Control</c> of a file, by its name (<see cref="CacheHeaders"/>).</param>
    /// <param name="types">Left out, a file's type goes by its extension. A file of unknown type is not served.</param>
    public static void UsePlainFiles(this WebApplication app, string address, string folder, Func<string, string> cacheFor, IContentTypeProvider? types = null)
    {
        // The folder may be filled later, by a publish or a copy, while the host runs.
        Directory.CreateDirectory(folder);
        var files = new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(folder),
            ContentTypeProvider = types ?? new FileExtensionContentTypeProvider(),
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = cacheFor(context.File.Name),
        };

        app.Map(address, served =>
        {
            served.Use(async (context, next) =>
            {
                if (HasDotName(context.Request.Path)) context.Response.StatusCode = StatusCodes.Status404NotFound;
                else await next(context);
            });
            served.UseStaticFiles(files);
            served.Run(context =>
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return Task.CompletedTask;
            });
        });
    }

    /// <summary>The path is already decoded, so <c>%2E</c> is a dot here.</summary>
    public static bool HasDotName(PathString path) =>
        (path.Value ?? "").Split('/', '\\').Any(name => name.StartsWith('.'));
}
