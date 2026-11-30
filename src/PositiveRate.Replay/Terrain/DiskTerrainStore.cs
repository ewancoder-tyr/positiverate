using System.IO.Compression;

namespace PositiveRate.Replay;

/// <summary>One deflated file per square degree under terrain/, named as X-Plane names its scenery: +38-123.terrain.</summary>
public sealed class DiskTerrainStore(string dataDir) : ITerrainStore
{
    private readonly string _dir = Path.Combine(dataDir, "terrain");

    private string PathFor(int south, int west) => Path.Combine(_dir, $"{south:+00;-00}{west:+000;-000}.terrain");

    public bool Has(int southDeg, int westDeg) => File.Exists(PathFor(southDeg, westDeg));

    public void Save(TerrainSquare square)
    {
        var path = PathFor(square.SouthDeg, square.WestDeg);
        if (File.Exists(path)) return;
        Directory.CreateDirectory(_dir);

        // Written beside and then moved, so a reader never sees half a file.
        var partial = path + ".partial";
        using (var file = File.Create(partial))
        using (var deflate = new DeflateStream(file, CompressionLevel.Optimal))
        using (var writer = new BinaryWriter(deflate))
        {
            writer.Write(square.Width);
            writer.Write(square.Height);
            foreach (var meters in square.Meters) writer.Write(meters);
        }

        File.Move(partial, path, overwrite: true);
    }

    public TerrainSquare? Load(int southDeg, int westDeg)
    {
        var path = PathFor(southDeg, westDeg);
        if (!File.Exists(path)) return null;
        try
        {
            using var reader = new BinaryReader(new DeflateStream(File.OpenRead(path), CompressionMode.Decompress));
            int width = reader.ReadInt32(), height = reader.ReadInt32();
            if (width < 2 || height < 2 || (long)width * height > PositiveRate.Protocol.TerrainHeights.MaxCount) return null;
            var meters = new short[width * height];
            for (var i = 0; i < meters.Length; i++) meters[i] = reader.ReadInt16();
            return new TerrainSquare(southDeg, westDeg, width, height, meters);
        }
        catch (Exception e) when (e is IOException or InvalidDataException)
        {
            return null;
        }
    }
}
