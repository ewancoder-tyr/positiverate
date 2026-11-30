using Microsoft.Extensions.FileProviders;

namespace PositiveRate.Site;

/// <summary>
/// The built website: its files, and for an address that is no file the website's page for a missing page, with status 404.
/// </summary>
public static class SiteFiles
{
    /// <summary>The page the website's build wrote for an address the site does not have.</summary>
    public const string MissingPage = "not-found/index.html";

    /// <summary>
    /// For a build that wrote no such page: the page that renders in the browser for addresses the build did not prerender,
    /// and the front page when the build wrote none of those either. Sent with status 200, since the browser decides what it shows.
    /// </summary>
    private static readonly string[] Shells = ["index.csr.html", "index.html"];

    public static void UseSiteFiles(this WebApplication app, string folder)
    {
        if (!Directory.Exists(folder))
        {
            app.Logger.LogWarning("The website is not built: {Folder} does not exist. Only the API and the catalog are served.", folder);
            return;
        }

        var provider = new PhysicalFileProvider(folder);

        // A page asked for without its last slash is sent to the address with it. The new address is written without scheme
        // or host: behind the reverse proxy the host is asked over plain http, and an address built from that would be wrong.
        app.Use(async (context, next) =>
        {
            var path = context.Request.Path.Value ?? "";
            var reading = HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method);
            if (reading && path.Length > 1 && !path.EndsWith('/') && !Path.HasExtension(path) && provider.GetFileInfo(path + "/index.html").Exists)
            {
                context.Response.StatusCode = StatusCodes.Status301MovedPermanently;
                context.Response.Headers.Location = context.Request.PathBase + path + "/" + context.Request.QueryString;
                context.Response.Headers.CacheControl = CacheHeaders.Revalidate;
                return;
            }

            await next(context);
        });
        app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = provider });
        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = provider,
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = CacheHeaders.ForSiteFile(context.File.Name),
        });

        app.MapFallback(async context =>
        {
            // A missing script or picture is missing: only an address that could be a page gets the page.
            if (Path.HasExtension(context.Request.Path.Value))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            // Every page of the site is a file, so an address that is none is a page the site does not have.
            var missing = provider.GetFileInfo(MissingPage);
            var page = missing.Exists ? missing : Shells.Select(provider.GetFileInfo).FirstOrDefault(file => file.Exists);
            if (page is null || missing.Exists) context.Response.StatusCode = StatusCodes.Status404NotFound;
            if (page is null) return;

            context.Response.ContentType = "text/html; charset=utf-8";
            context.Response.Headers.CacheControl = CacheHeaders.Revalidate;
            await context.Response.SendFileAsync(page);
        }).WithMetadata(new HttpMethodMetadata([HttpMethods.Get, HttpMethods.Head]));
    }
}
