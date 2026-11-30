namespace PositiveRate.Site;

/// <summary>
/// The catalog's folder, served as plain files. The publisher keeps its own folders there (<c>.voice-cache</c>, <c>.work</c>),
/// which are never served. Nothing here reads the catalog: a school does that, with what it downloads.
/// </summary>
public static class CatalogFiles
{
    public const string Address = "/catalog";

    /// <summary>The one file whose content changes under the same name.</summary>
    public const string IndexName = "index.json";

    public static void UseCatalogFiles(this WebApplication app, string folder) =>
        app.UsePlainFiles(Address, folder, name => name == IndexName ? CacheHeaders.Revalidate : CacheHeaders.Archive);
}
