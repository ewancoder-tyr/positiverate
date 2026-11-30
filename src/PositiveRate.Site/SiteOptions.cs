namespace PositiveRate.Site;

/// <summary>A path that is not absolute is relative to the content root.</summary>
public sealed class SiteOptions
{
    public const string Section = "Site";

    /// <summary>The folder of the prerendered website (the <c>browser</c> folder of <c>ng build site</c>).</summary>
    public string WebRoot { get; set; } = "web";

    /// <summary>The catalog's folder, as <c>positiverate-publish</c> writes it: the index and the course archives.</summary>
    public string CatalogDir { get; set; } = "catalog";

    /// <summary>The program's downloads, as <c>packaging/build-release.sh</c> writes them into <c>release/</c>.</summary>
    public string DownloadsDir { get; set; } = "downloads";

    /// <summary>Where problem reports sent by schools are kept until they are fetched. The one folder the host writes to.</summary>
    public string ReportsDir { get; set; } = "reports";

    /// <summary>The most one report may weigh. A recording of an hour with its course is about this much.</summary>
    public long ReportMaxBytes { get; set; } = 48L * 1024 * 1024;

    /// <summary>The most the reports folder may hold. Once it does, reports are refused until some are fetched.</summary>
    public long ReportsMaxBytes { get; set; } = 2L * 1024 * 1024 * 1024;

    /// <summary>How many reports one address may send in an hour.</summary>
    public int ReportsPerHour { get; set; } = 6;

    public static SiteOptions From(IConfiguration configuration, string contentRoot)
    {
        var options = configuration.GetSection(Section).Get<SiteOptions>() ?? new SiteOptions();
        options.WebRoot = Path.GetFullPath(options.WebRoot, contentRoot);
        options.CatalogDir = Path.GetFullPath(options.CatalogDir, contentRoot);
        options.DownloadsDir = Path.GetFullPath(options.DownloadsDir, contentRoot);
        options.ReportsDir = Path.GetFullPath(options.ReportsDir, contentRoot);
        return options;
    }
}
