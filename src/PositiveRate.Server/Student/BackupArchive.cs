using PositiveRate.Protocol;
using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PositiveRate.Server;

/// <summary>What a backup says about itself, in <see cref="BackupArchive.ManifestEntry"/>.</summary>
/// <param name="Format">The layout of the archive. Raised only when an earlier school could not read the new one.</param>
/// <param name="Replays">The flights' telemetry is in it.</param>
public sealed record BackupManifest(int Format, DateTimeOffset MadeAt, bool Replays, int Recordings, int Flights);

/// <summary>
/// The layout of a backup: one zip holding its manifest, the student's progress as a database of the school's schema, and,
/// when asked for, each flight's telemetry exactly as the school keeps it. The telemetry is compressed already, so it is stored as it is.
/// </summary>
public static partial class BackupArchive
{
    public const int CurrentFormat = 1;
    public const string ManifestEntry = "positiverate-backup.json";
    public const string ProgressEntry = "progress.db";
    private const string TelemetryFolder = "telemetry/";
    private const string TelemetryEnding = ".jsonl.gz";

    /// <summary>The most a backup's progress may unpack to. A student's records are a few megabytes.</summary>
    public const long MaxProgressBytes = 1L << 30;

    public static string TelemetryEntry(string flightId) => TelemetryFolder + flightId + TelemetryEnding;

    /// <summary>Null when the entry is not a flight's telemetry, or names a flight in a way no school would.</summary>
    public static string? FlightOf(string entryName) =>
        entryName.StartsWith(TelemetryFolder, StringComparison.Ordinal) && entryName.EndsWith(TelemetryEnding, StringComparison.Ordinal)
        && entryName[TelemetryFolder.Length..^TelemetryEnding.Length] is var id && PlainId().IsMatch(id) ? id : null;

    /// <summary>A flight id as the school makes them, safe to name a file by.</summary>
    public static bool IsPlainId(string id) => PlainId().IsMatch(id);

    public static void WriteManifest(ZipArchive zip, BackupManifest manifest)
    {
        using var stream = zip.CreateEntry(ManifestEntry, CompressionLevel.Optimal).Open();
        JsonSerializer.Serialize(stream, manifest, ProtocolInfo.Json);
    }

    /// <exception cref="InvalidRequestException">The file is not a backup, or a newer school made it.</exception>
    public static BackupManifest ReadManifest(ZipArchive zip)
    {
        var entry = zip.GetEntry(ManifestEntry) ?? throw new InvalidRequestException("This file isn't a backup of the school.");
        BackupManifest? manifest;
        try
        {
            using var stream = entry.Open();
            manifest = JsonSerializer.Deserialize<BackupManifest>(stream, ProtocolInfo.Json);
        }
        catch (JsonException)
        {
            throw new InvalidRequestException("This backup can't be read: what it says about itself is damaged.");
        }

        if (manifest is null || manifest.Format < 1) throw new InvalidRequestException("This backup can't be read: what it says about itself is damaged.");
        if (manifest.Format > CurrentFormat) throw new InvalidRequestException("This backup was made by a newer version of the school. Update the school, then restore it.");
        return manifest;
    }

    [GeneratedRegex("^[A-Za-z0-9-]{1,64}$")]
    private static partial Regex PlainId();
}
