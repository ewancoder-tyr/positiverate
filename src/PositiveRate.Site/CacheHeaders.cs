using System.Text.RegularExpressions;

namespace PositiveRate.Site;

public static partial class CacheHeaders
{
    /// <summary>Never kept: an answer that is true only now.</summary>
    public const string Never = "no-store";

    /// <summary>Kept, but asked about every time: a file whose name stays while its content changes (a page, the catalog's index).</summary>
    public const string Revalidate = "no-cache";

    /// <summary>Kept for good: a file with a hash of its content in its name.</summary>
    public const string Forever = "public, max-age=31536000, immutable";

    /// <summary>
    /// Kept for an hour: a course archive. Its name holds the course's version, but a version can be withdrawn and published again,
    /// and a school refuses an archive whose checksum is not the index's, so an old copy must not live long.
    /// </summary>
    public const string Archive = "public, max-age=3600";

    /// <summary>For a file of the built website: forever when the build put a hash in its name (<c>main-AB12CD34.js</c>).</summary>
    public static string ForSiteFile(string name) => Hashed().IsMatch(name) ? Forever : Revalidate;

    [GeneratedRegex(@"-[A-Z0-9]{8}\.[a-z0-9]+$")]
    private static partial Regex Hashed();
}
