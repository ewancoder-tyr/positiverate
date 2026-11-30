using System.IO.Compression;
using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

public sealed record BackupFile(Stream Archive, string FileName);

/// <summary>
/// Everything the school keeps about a student, as one file to keep anywhere and put back on any computer: the school has no cloud.
/// Progress, grades, exams, the logbook, and settings are always in it; the flights' telemetry (the replays, and what grading again
/// needs) only when asked, because it is almost all of the size.
/// A recording restored without its telemetry keeps its grade, its pass, and its line in the logbook.
/// </summary>
public sealed class StudentBackup(IBackupStore store, BackupWriter writer, IFlightStore flights, ITelemetryStore telemetry, LiveFlights live, LogbookService logbook, StudentService student, BeforeRestore before, IConfiguration config, TimeProvider time)
{
    private readonly string _dataDir = Path.GetFullPath(config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required."));

    /// <summary>How much the student's data takes now, and how much a backup of it will.</summary>
    public BackupSizes Sizes(string userId)
    {
        using var work = Work();
        var progress = Path.Combine(work.Path, BackupArchive.ProgressEntry);
        var records = writer.Progress(userId, progress);
        var replays = flights.ListFlights(userId).Select(f => telemetry.Size(f.Id)).Where(size => size > 0).ToList();
        return new BackupSizes(new FileInfo(progress).Length, Packed(progress), replays.Sum(), replays.Count, records.Recordings, records.FlightIds.Count);
    }

    /// <summary>The zip is written whole into the data folder first and deleted once sent, so a backup that can't be made is an error and never half a download.</summary>
    /// <exception cref="ConflictException">An exercise is being recorded: its recording isn't finished, so it would be restored as broken.</exception>
    public BackupFile Export(string userId, bool replays)
    {
        RequireNoRecording(userId);
        // Every line of the logbook is worked out now, so a backup without telemetry still has them all.
        logbook.Build(userId);

        var file = TemporaryFile("backup");
        try
        {
            using (var work = Work()) writer.Write(userId, file, work.Path, replays);

            file.Position = 0;
            return new BackupFile(file, $"positiverate-backup-{time.GetLocalNow():yyyy-MM-dd}{(replays ? "" : "-no-replays")}.zip");
        }
        catch
        {
            file.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Replaces the student's data with a backup's. Nothing is changed until the whole backup has been read and checked. What it replaces is
    /// first kept aside as a backup (<see cref="BeforeRestore"/>), with the telemetry of every flight the restored data does not have.
    /// The flight connected right now stays, as it does when the data is cleared.
    /// </summary>
    /// <exception cref="ConflictException">An exercise is being recorded.</exception>
    /// <exception cref="InvalidRequestException">The file is not a backup, is damaged, or a newer school made it.</exception>
    public async Task<BackupRestored> RestoreAsync(string userId, Stream upload, CancellationToken ct)
    {
        RequireNoRecording(userId);
        await using var file = TemporaryFile("restore");
        await upload.CopyToAsync(file, ct);
        file.Position = 0;

        using var work = Work();
        using var zip = Open(file);
        var manifest = BackupArchive.ReadManifest(zip);
        var progress = Path.Combine(work.Path, BackupArchive.ProgressEntry);
        Unpack(zip, progress);
        var records = store.Read(progress);
        var restoredFlights = records.FlightIds.ToHashSet();
        if (restoredFlights.Any(id => !BackupArchive.IsPlainId(id))) throw new InvalidRequestException("This backup can't be read: it names a flight in a way the school never does.");
        var carried = zip.Entries.Select(e => (Entry: e, Flight: BackupArchive.FlightOf(e.FullName))).Where(e => e.Flight is not null && restoredFlights.Contains(e.Flight)).ToList();
        if (carried.Any(e => e.Entry.Length > DiskTelemetryStore.MaxKeptBytes)) throw new InvalidRequestException("This backup can't be read: one of its flights is far larger than any recording.");

        using var held = live.HoldStored();
        RequireNoRecording(userId);
        var keep = live.ForUser(userId)?.Flight.Id;
        var dropped = flights.ListFlights(userId).Select(f => f.Id).Where(id => id != keep && !restoredFlights.Contains(id)).ToList();
        using var asideWork = Work();
        var aside = before.Keep(userId, asideWork.Path, dropped);

        var written = new List<string>();
        try
        {
            foreach (var (entry, flight) in carried)
            {
                if (telemetry.Exists(flight!)) continue;
                using (var stream = entry.Open()) telemetry.RestoreKept(flight!, stream);
                written.Add(flight!);
            }

            store.Restore(userId, progress, keep);
        }
        catch
        {
            // The database was left as it was, so the telemetry put back for it belongs to nothing.
            foreach (var flight in written) telemetry.Delete(flight);
            throw;
        }

        foreach (var flight in dropped) telemetry.Delete(flight);
        student.Changed(userId);
        var missing = records.FlightIds.Count(id => !telemetry.Exists(id));
        return new BackupRestored(records.Recordings, records.FlightIds.Count, manifest.MadeAt, missing, aside);
    }

    private static ZipArchive Open(Stream file)
    {
        try
        {
            return new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
        }
        catch (InvalidDataException)
        {
            throw new InvalidRequestException("This file isn't a backup of the school: it isn't a zip file.");
        }
    }

    private static void Unpack(ZipArchive zip, string progress)
    {
        var entry = zip.GetEntry(BackupArchive.ProgressEntry) ?? throw new InvalidRequestException("This backup can't be read: its progress is missing.");
        if (entry.Length > BackupArchive.MaxProgressBytes) throw new InvalidRequestException("This backup can't be read: its progress is far larger than any student's.");
        try
        {
            entry.ExtractToFile(progress);
        }
        catch (InvalidDataException)
        {
            throw new InvalidRequestException("This backup can't be read: its progress is damaged.");
        }
    }

    /// <summary>How small the progress gets in the zip.</summary>
    private static long Packed(string file)
    {
        var counted = new CountingStream();
        using (var deflate = new DeflateStream(counted, CompressionLevel.Optimal, leaveOpen: true))
        using (var source = File.OpenRead(file))
            source.CopyTo(deflate);
        return counted.Length;
    }

    private void RequireNoRecording(string userId)
    {
        if (live.ForUser(userId)?.IsRecording == true) throw new ConflictException("End the exercise in progress first.");
    }

    private FileStream TemporaryFile(string kind)
    {
        Directory.CreateDirectory(_dataDir);
        return new FileStream(Path.Combine(_dataDir, $"{kind}-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
    }

    private WorkFolder Work() => new(Path.Combine(_dataDir, $"backup-{Guid.NewGuid():N}.tmp"));

    /// <summary>A folder for one backup's work, deleted when disposed.</summary>
    private sealed class WorkFolder : IDisposable
    {
        public WorkFolder(string path)
        {
            Path = path;
            Directory.CreateDirectory(path);
        }

        public string Path { get; }

        public void Dispose()
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(Path)) Directory.Delete(Path, recursive: true);
        }
    }

    /// <summary>Counts what is written to it and keeps none of it.</summary>
    private sealed class CountingStream : Stream
    {
        private long _length;

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => _length;
        public override long Position { get => _length; set => throw new NotSupportedException(); }
        public override void Flush() { }
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => _length += count;
        public override void Write(ReadOnlySpan<byte> buffer) => _length += buffer.Length;
    }
}
