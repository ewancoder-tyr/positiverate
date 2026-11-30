namespace PositiveRate.Site;

/// <summary>
/// Everything the public website's host answers, in the order a request meets it: the catalog, the downloads, the website's files, the API (health, and the inbox for problem reports),
/// and the website's own page for an address none of them has.
/// </summary>
public static class SiteHost
{
    public static WebApplication MapPositiveRateSite(this WebApplication app)
    {
        var options = SiteOptions.From(app.Configuration, app.Environment.ContentRootPath);
        app.UseCatalogFiles(options.CatalogDir);
        app.UseDownloadFiles(options.DownloadsDir);
        app.UseSiteFiles(options.WebRoot);

        // Said here, so that the files above are looked for before an address is matched to an endpoint:
        // otherwise the page for unknown addresses would answer for the front page too.
        app.UseRouting();
        // Before the health endpoint, which also answers for every other address under /api.
        app.MapReports(options);
        app.MapHealth();
        return app;
    }
}
