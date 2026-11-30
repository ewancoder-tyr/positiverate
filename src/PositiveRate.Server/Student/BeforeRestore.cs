using Microsoft.Extensions.Configuration;

namespace PositiveRate.Server;

/// <summary>
/// What a restored backup replaces, kept aside as a backup in <c>before-restore/</c> of the data folder: the student's progress as it was,
/// with the telemetry of every flight the restored data does not have. A backup restored by mistake is undone by restoring this one.
/// The last <see cref="Kept"/> are kept.
/// </summary>
public sealed class BeforeRestore(BackupWriter writer, IConfiguration config, TimeProvider time)
{
    public const int Kept = 3;

    private readonly string _folder = Path.Combine(Path.GetFullPath(config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required.")), "before-restore");

    /// <returns>The path of the backup written.</returns>
    /// <param name="work">An empty folder to work in.</param>
    /// <param name="dropped">The flights the restore is about to delete: their telemetry goes into the backup.</param>
    public string Keep(string userId, string work, IReadOnlyCollection<string> dropped)
    {
        Directory.CreateDirectory(_folder);
        var file = FreeName($"positiverate-backup-{time.GetLocalNow():yyyy-MM-dd-HHmmss}");
        var partial = file + ".partial";
        using (var stream = new FileStream(partial, FileMode.Create, FileAccess.Write))
            writer.Write(userId, stream, work, replays: false, alsoTelemetryOf: dropped);
        File.Move(partial, file);

        foreach (var old in Directory.GetFiles(_folder, "positiverate-backup-*.zip").OrderByDescending(File.GetLastWriteTimeUtc).Skip(Kept)) File.Delete(old);
        return file;
    }

    /// <summary>A number is added when two restores fall in the same second: one never overwrites another.</summary>
    private string FreeName(string name)
    {
        var file = Path.Combine(_folder, name + ".zip");
        for (var n = 2; File.Exists(file); n++) file = Path.Combine(_folder, $"{name}-{n}.zip");
        return file;
    }
}
