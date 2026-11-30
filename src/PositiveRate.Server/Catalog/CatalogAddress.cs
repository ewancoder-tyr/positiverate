using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>
/// Where the course catalog is, from configuration (<c>Catalog:Address</c>): the folder that holds its index and its archives.
/// With none set the school has no catalog and never calls out for one. It also holds every download to the catalog itself:
/// an archive's address comes from the index, which another machine wrote, so it is taken only on the catalog's own host,
/// port, and scheme. The scheme is https; plain http is taken only for a catalog on this computer, so one can be tried locally.
/// </summary>
public sealed class CatalogAddress
{
    public CatalogAddress(IConfiguration config) : this(config["Catalog:Address"])
    {
    }

    public CatalogAddress(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return;

        IsSet = true;
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var folder) || (folder.Scheme != Uri.UriSchemeHttps && folder.Scheme != Uri.UriSchemeHttp) || folder.UserInfo.Length > 0)
        {
            Problem = "The catalog's address (Catalog:Address in appsettings.json) is not a web address.";
            return;
        }

        Host = folder.Host;
        if (folder.Scheme == Uri.UriSchemeHttp && !folder.IsLoopback)
        {
            Problem = "The catalog's address (Catalog:Address in appsettings.json) must begin with https.";
            return;
        }

        // The address is a folder: without the slash at its end, the index would be looked for beside it.
        var path = folder.AbsolutePath.EndsWith('/') ? folder.AbsolutePath : folder.AbsolutePath + "/";
        Index = new Uri(new UriBuilder(folder.Scheme, folder.Host, folder.Port, path).Uri, CatalogIndex.FileName);
    }

    /// <summary>Whether an address is configured, usable or not.</summary>
    public bool IsSet { get; }

    /// <summary>Shown to the student as where the list comes from. Null when none is set or the address is not one.</summary>
    public string? Host { get; }

    /// <summary>What is wrong with the address as it is set. Null when it can be used, or none is set.</summary>
    public string? Problem { get; }

    /// <summary>Null when none is set or the address can't be used.</summary>
    public Uri? Index { get; }

    /// <exception cref="CatalogException">The index gives it an address that is not the catalog's own.</exception>
    public Uri Archive(CatalogEntry entry) => Archive(entry.Url, entry.Title);

    /// <summary>The address a course's or a voice's archive is downloaded from.</summary>
    /// <param name="url">The address the index gives it.</param>
    /// <param name="title">What it is, for the message.</param>
    /// <exception cref="CatalogException">The index gives it an address that is not the catalog's own.</exception>
    public Uri Archive(string url, string title)
    {
        var index = Index ?? throw new CatalogException(Problem ?? "This school has no catalog.");
        if (Uri.TryCreate(index, url, out var archive) && archive.Scheme == index.Scheme && archive.Port == index.Port && archive.UserInfo.Length == 0
            && string.Equals(archive.IdnHost, index.IdnHost, StringComparison.OrdinalIgnoreCase))
            return archive;

        throw new CatalogException($"The catalog lists {title} at an address that is not the catalog's own ({index.Host}), and the school downloads from nowhere else. Nothing was downloaded.");
    }
}
