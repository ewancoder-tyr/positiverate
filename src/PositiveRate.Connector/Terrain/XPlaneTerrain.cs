using SharpCompress.Archives.SevenZip;

namespace PositiveRate.Connector;

/// <summary>Where the connector gets the ground heights of a square degree. Null when it has none for that square.</summary>
public interface ITerrainSource
{
    Task<ElevationGrid?> ReadAsync(int southDeg, int westDeg, CancellationToken ct);
}

/// <summary>
/// Reads the sim's own ground heights from X-Plane 12's global scenery on this machine. Each square degree is one DSF file,
/// a 7-Zip archive of about 9 MB holding some 21 MB, in a folder per ten degrees. A square with no file (open sea) has nothing.
/// Custom scenery that replaces the global mesh is not read.
/// </summary>
public sealed class XPlaneTerrain(Func<string?> xPlaneFolder) : ITerrainSource
{
    /// <summary>X-Plane's largest squares unpack to some tens of megabytes. A file far beyond that is no scenery, and is not worth the memory.</summary>
    internal const long MaxDsfBytes = 1024L * 1024 * 1024;

    public Task<ElevationGrid?> ReadAsync(int southDeg, int westDeg, CancellationToken ct) =>
        // Unpacking is a second or so of work, kept off the thread that streams the flight.
        Task.Run(() => Read(southDeg, westDeg), ct);

    /// <summary>The scenery file of a square, relative to X-Plane's folder: "+30-130/+38-123.dsf" for the square south-west at 38° N 123° W.</summary>
    public static string FileOf(int southDeg, int westDeg)
    {
        var folderSouth = (int)Math.Floor(southDeg / 10.0) * 10;
        var folderWest = (int)Math.Floor(westDeg / 10.0) * 10;
        return Path.Combine(Name(folderSouth, folderWest), Name(southDeg, westDeg) + ".dsf");
    }

    private static string Name(int lat, int lon) => $"{lat:+00;-00}{lon:+000;-000}";

    private ElevationGrid? Read(int southDeg, int westDeg)
    {
        if (xPlaneFolder() is not { } folder) return null;
        var path = Path.Combine(folder, "Global Scenery", "X-Plane 12 Global Scenery", "Earth nav data", FileOf(southDeg, westDeg));
        if (!File.Exists(path)) return null;

        var dsf = Unpack(path);
        return dsf is null ? null : DsfElevation.Read(dsf, southDeg, westDeg);
    }

    /// <summary>The DSF itself: the one file inside the 7-Zip archive, or the file as it is when it isn't packed.</summary>
    private static byte[]? Unpack(string path)
    {
        using var file = File.OpenRead(path);
        Span<byte> start = stackalloc byte[2];
        file.ReadExactly(start);
        file.Position = 0;
        if (start[0] != '7' || start[1] != 'z') return file.Length <= MaxDsfBytes ? File.ReadAllBytes(path) : null;

        using var archive = SevenZipArchive.OpenArchive(file);
        var entry = archive.Entries.FirstOrDefault(e => !e.IsDirectory);
        if (entry is null) return null;
        using var data = entry.OpenEntryStream();
        using var copy = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = data.Read(buffer)) > 0)
        {
            // Counted while unpacking: a small archive can say it holds anything.
            if (copy.Length + read > MaxDsfBytes) return null;
            copy.Write(buffer, 0, read);
        }

        return copy.ToArray();
    }
}
