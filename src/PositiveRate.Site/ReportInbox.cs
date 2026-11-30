using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;

namespace PositiveRate.Site;

public enum ReportRefusal
{
    /// <summary>Larger than one report may be.</summary>
    TooLarge,

    /// <summary>The inbox holds as much as it may: nothing more is taken until some of it is fetched.</summary>
    Full,

    /// <summary>Not a zip a school makes.</summary>
    NotAReport,
}

/// <summary>The name a report was kept under, or why it was not kept.</summary>
public sealed record ReportTaken(string? Id, ReportRefusal? Refusal);

/// <summary>
/// The folder problem reports from schools are kept in until they are fetched (<c>site/reports-down.mjs</c>). Anyone can send one, so it only
/// ever takes: a report is checked for its shape, written under a name made here, and never opened, unpacked, listed, or served again.
/// What one report and the whole folder may weigh is limited, so the worst a flood does is fill the inbox, and the site goes on.
/// </summary>
public sealed class ReportInbox(SiteOptions options, TimeProvider time)
{
    /// <summary>What a school names the entry that describes its report.</summary>
    private const string AboutEntry = "report.json";
    private const long MaxAboutBytes = 256 * 1024;

    /// <summary>A report holds a course's files, a few hundred at most.</summary>
    private const int MaxEntries = 5000;
    private const string Ending = ".zip";
    private const string Unfinished = ".partial";

    public async Task<ReportTaken> TakeAsync(Stream body, CancellationToken ct)
    {
        Directory.CreateDirectory(options.ReportsDir);
        if (Held() + options.ReportMaxBytes > options.ReportsMaxBytes) return new ReportTaken(null, ReportRefusal.Full);

        var id = $"{time.GetUtcNow():yyyyMMdd-HHmmss}-{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(4))}";
        var partial = Path.Combine(options.ReportsDir, id + Unfinished);
        try
        {
            await using (var file = new FileStream(partial, FileMode.CreateNew, FileAccess.ReadWrite))
            {
                if (!await CopyAsync(body, file, ct)) return new ReportTaken(null, ReportRefusal.TooLarge);

                file.Position = 0;
                if (!LooksLikeAReport(file)) return new ReportTaken(null, ReportRefusal.NotAReport);
            }

            File.Move(partial, Path.Combine(options.ReportsDir, id + Ending));
            return new ReportTaken(id, null);
        }
        finally
        {
            File.Delete(partial);
        }
    }

    /// <summary>Everything in the folder, a report cut short included.</summary>
    private long Held() => new DirectoryInfo(options.ReportsDir).EnumerateFiles().Sum(f => f.Length);

    /// <returns>False when the body is larger than a report may be.</returns>
    private async Task<bool> CopyAsync(Stream body, FileStream file, CancellationToken ct)
    {
        var buffer = new byte[81920];
        int read;
        while ((read = await body.ReadAsync(buffer, ct)) > 0)
        {
            if (file.Length + read > options.ReportMaxBytes) return false;

            await file.WriteAsync(buffer.AsMemory(0, read), ct);
        }

        return true;
    }

    /// <summary>A zip whose description is a JSON object with the student's words. Nothing else of it is read.</summary>
    private static bool LooksLikeAReport(Stream file)
    {
        try
        {
            using var zip = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            if (zip.Entries.Count > MaxEntries || zip.GetEntry(AboutEntry) is not { Length: <= MaxAboutBytes } about) return false;

            using var stream = about.Open();
            using var json = JsonDocument.Parse(stream);
            return json.RootElement.ValueKind == JsonValueKind.Object
                && json.RootElement.TryGetProperty("description", out var description) && description.ValueKind == JsonValueKind.String;
        }
        catch (Exception e) when (e is InvalidDataException or JsonException)
        {
            return false;
        }
    }
}
