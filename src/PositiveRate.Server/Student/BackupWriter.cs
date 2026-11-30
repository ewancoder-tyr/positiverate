using System.IO.Compression;

namespace PositiveRate.Server;

public sealed class BackupWriter(IBackupStore store, ITelemetryStore telemetry, LiveFlights live, TimeProvider time)
{
    /// <param name="work">An empty folder for the progress on its way into the zip.</param>
    /// <param name="replays">Every flight's telemetry goes in. <paramref name="alsoTelemetryOf"/> goes in either way.</param>
    /// <param name="alsoTelemetryOf">Flights whose telemetry goes in although they are not among the progress's flights: those a restore is about to drop.</param>
    public BackupRecords Write(string userId, Stream to, string work, bool replays, IReadOnlyCollection<string>? alsoTelemetryOf = null)
    {
        var progress = Path.Combine(work, BackupArchive.ProgressEntry);
        var records = Progress(userId, progress);
        using var zip = new ZipArchive(to, ZipArchiveMode.Create, leaveOpen: true);
        BackupArchive.WriteManifest(zip, new BackupManifest(BackupArchive.CurrentFormat, time.GetUtcNow(), replays, records.Recordings, records.FlightIds.Count));
        zip.CreateEntryFromFile(progress, BackupArchive.ProgressEntry, CompressionLevel.Optimal);
        var flights = (replays ? records.FlightIds : []).Concat(alsoTelemetryOf ?? []).Distinct();
        foreach (var id in flights) AddTelemetry(zip, id);
        return records;
    }

    /// <summary>Writes the student's progress as its own database file. Returns what it holds.</summary>
    public BackupRecords Progress(string userId, string file)
    {
        store.Write(userId, file);
        return store.Read(file);
    }

    private void AddTelemetry(ZipArchive zip, string flightId)
    {
        live.Find(flightId)?.FlushTelemetry();
        using var kept = telemetry.OpenKept(flightId);
        if (kept is null) return;

        using var entry = zip.CreateEntry(BackupArchive.TelemetryEntry(flightId), CompressionLevel.NoCompression).Open();
        kept.CopyTo(entry);
    }
}
