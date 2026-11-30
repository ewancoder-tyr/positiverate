using System.Buffers.Binary;
using System.Text;

namespace PositiveRate.Connector;

/// <summary>A square degree of ground heights: whole meters on a grid that includes both edges, south row first.</summary>
public sealed record ElevationGrid(int SouthDeg, int WestDeg, int Width, int Height, short[] Meters);

/// <summary>
/// Reads the raster named "elevation" from an X-Plane scenery file (DSF), already unpacked from its 7-Zip archive.
/// The format is Laminar's published DSF: an 8-byte cookie, a 4-byte version, then atoms of a 4-byte id and a 4-byte size
/// that counts the atom's own header. Raster names are in DEFN/DEMN; the rasters are DEMI (info) and DEMD (data) pairs in DEMS, in that order.
/// Checked against X-Plane 12's global scenery: elevation is 1201 × 1201 signed 16-bit meters, scale 1, offset 0, south row first.
/// </summary>
public static class DsfElevation
{
    private static readonly byte[] Cookie = "XPLNEDSF"u8.ToArray();
    private const string ElevationLayer = "elevation";

    /// <summary>The elevation raster, or null when the file has none or it isn't one this reader understands.</summary>
    public static ElevationGrid? Read(ReadOnlyMemory<byte> dsf, int southDeg, int westDeg)
    {
        // The last 16 bytes are an MD5 of the rest, not an atom.
        if (dsf.Length < 12 + 16 || !dsf.Span[..8].SequenceEqual(Cookie)) return null;
        var atoms = dsf[12..^16];

        var names = Atom(atoms, "DEFN") is { } defn && Atom(defn, "DEMN") is { } demn ? Strings(demn.Span) : [];
        var layer = names.IndexOf(ElevationLayer);
        if (layer < 0 || Atom(atoms, "DEMS") is not { } dems) return null;

        var index = 0;
        ReadOnlyMemory<byte> info = default;
        foreach (var (id, body) in Atoms(dems))
        {
            if (id == "DEMI") info = body;
            else if (id == "DEMD" && index++ == layer) return Raster(info.Span, body.Span, southDeg, westDeg);
        }

        return null;
    }

    /// <summary>
    /// DEMI: version (1 byte), bytes per height, flags (2 bytes; the low two bits are the number type: 0 float, 1 signed, 2 unsigned),
    /// width and height (4 bytes each), then a scale and an offset applied to every value.
    /// </summary>
    private static ElevationGrid? Raster(ReadOnlySpan<byte> info, ReadOnlySpan<byte> data, int southDeg, int westDeg)
    {
        if (info.Length < 20) return null;
        int bytes = info[1], type = BinaryPrimitives.ReadUInt16LittleEndian(info[2..]) & 3;
        var width = BinaryPrimitives.ReadInt32LittleEndian(info[4..]);
        var height = BinaryPrimitives.ReadInt32LittleEndian(info[8..]);
        var scale = BinaryPrimitives.ReadSingleLittleEndian(info[12..]);
        var offset = BinaryPrimitives.ReadSingleLittleEndian(info[16..]);
        if (width < 2 || height < 2 || (long)width * height > PositiveRate.Protocol.TerrainHeights.MaxCount) return null;
        if (data.Length < (long)width * height * bytes) return null;

        var meters = new short[width * height];
        for (var i = 0; i < meters.Length; i++)
        {
            double value = (type, bytes) switch
            {
                (1, 2) => BinaryPrimitives.ReadInt16LittleEndian(data[(i * 2)..]),
                (2, 2) => BinaryPrimitives.ReadUInt16LittleEndian(data[(i * 2)..]),
                (0, 4) => BinaryPrimitives.ReadSingleLittleEndian(data[(i * 4)..]),
                (1, 1) => (sbyte)data[i],
                (2, 1) => data[i],
                _ => double.NaN,
            };
            if (double.IsNaN(value)) return null;
            meters[i] = (short)Math.Clamp(Math.Round(value * scale + offset), short.MinValue, short.MaxValue);
        }

        return new ElevationGrid(southDeg, westDeg, width, height, meters);
    }

    /// <summary>The body of the first atom with this id at one level, or null.</summary>
    private static ReadOnlyMemory<byte>? Atom(ReadOnlyMemory<byte> level, string wanted)
    {
        foreach (var (id, body) in Atoms(level)) if (id == wanted) return body;
        return null;
    }

    /// <summary>The atoms at one level. An id is stored as a little-endian 32-bit number, so its letters come reversed.</summary>
    private static IEnumerable<(string Id, ReadOnlyMemory<byte> Body)> Atoms(ReadOnlyMemory<byte> level)
    {
        var next = 0;
        while (next + 8 <= level.Length)
        {
            var size = BinaryPrimitives.ReadInt32LittleEndian(level.Span[(next + 4)..]);
            if (size < 8 || next + size > level.Length) yield break;

            var id = level.Span.Slice(next, 4).ToArray();
            Array.Reverse(id);
            yield return (Encoding.ASCII.GetString(id), level.Slice(next + 8, size - 8));
            next += size;
        }
    }

    private static List<string> Strings(ReadOnlySpan<byte> table) =>
        [.. Encoding.ASCII.GetString(table).Split('\0', StringSplitOptions.RemoveEmptyEntries)];
}
