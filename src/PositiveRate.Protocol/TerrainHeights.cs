using System.IO.Compression;

namespace PositiveRate.Protocol;

/// <summary>
/// How a <see cref="TerrainMessage"/> carries its heights: 16-bit signed meters, little-endian, deflated, in base 64.
/// A square of 1201 × 1201 heights is 2.9 MB raw. Hilly land deflates to about half, which is some 1.9 MB of text.
/// </summary>
public static class TerrainHeights
{
    /// <summary>The most heights one square may have: X-Plane 12's global scenery grid, 1201 × 1201 (about 90 m apart).</summary>
    public const int MaxCount = 1201 * 1201;

    public static string Encode(ReadOnlySpan<short> meters)
    {
        // The wire format is little-endian, and the bytes below are written in the platform's order.
        if (!BitConverter.IsLittleEndian) throw new PlatformNotSupportedException("Terrain heights are written little-endian.");
        var raw = new byte[meters.Length * 2];
        for (var i = 0; i < meters.Length; i++) BitConverter.TryWriteBytes(raw.AsSpan(i * 2), meters[i]);

        using var packed = new MemoryStream();
        using (var deflate = new DeflateStream(packed, CompressionLevel.Optimal, leaveOpen: true)) deflate.Write(raw);
        return Convert.ToBase64String(packed.GetBuffer(), 0, (int)packed.Length);
    }

    /// <summary>The heights, or null when the text isn't exactly <paramref name="count"/> of them.</summary>
    public static short[]? Decode(string text, int count)
    {
        if (count <= 0 || count > MaxCount) return null;
        try
        {
            using var deflate = new DeflateStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress);
            var raw = new byte[count * 2];
            deflate.ReadExactly(raw);
            // One byte more means the text holds more heights than it says.
            if (deflate.ReadByte() != -1) return null;

            var meters = new short[count];
            for (var i = 0; i < count; i++) meters[i] = BitConverter.ToInt16(raw, i * 2);
            return meters;
        }
        catch (Exception e) when (e is FormatException or InvalidDataException or EndOfStreamException)
        {
            return null;
        }
    }
}
