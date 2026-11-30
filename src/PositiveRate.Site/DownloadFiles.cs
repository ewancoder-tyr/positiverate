using Microsoft.AspNetCore.StaticFiles;

namespace PositiveRate.Site;

/// <summary>
/// The program's downloads, served as plain files: one file per system and version, the GPL source archive, and
/// <see cref="Checksums"/>, mirrored from the published release when the site is deployed (<c>site/downloads</c>). The Download page
/// names them (<c>web/projects/site/src/app/release.ts</c>). A file's name holds its version, and a release is never built again under the same one.
/// </summary>
public static class DownloadFiles
{
    public const string Address = "/downloads";

    /// <summary>Names no version, so its content changes under the same name.</summary>
    public const string Checksums = "SHA256SUMS";

    public static void UseDownloadFiles(this WebApplication app, string folder) =>
        app.UsePlainFiles(Address, folder, name => name == Checksums ? CacheHeaders.Revalidate : CacheHeaders.Archive, new Types());

    /// <summary>The usual types (.zip, .gz), plus an AppImage, and the checksums as text.</summary>
    private sealed class Types : IContentTypeProvider
    {
        private readonly FileExtensionContentTypeProvider _usual = new();

        public Types() => _usual.Mappings[".AppImage"] = "application/vnd.appimage";

        public bool TryGetContentType(string subpath, out string contentType)
        {
            if (Path.GetFileName(subpath) == Checksums)
            {
                contentType = "text/plain";
                return true;
            }

            return _usual.TryGetContentType(subpath, out contentType!);
        }
    }
}
