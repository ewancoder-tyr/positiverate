using System.Buffers.Binary;
using System.IO.Compression;

namespace PositiveRate.Replay;

/// <summary>
/// Writes heights as a PNG in the Terrarium encoding the replay already reads from the online elevation tiles:
/// meters + 32768 split into red × 256 + green + blue / 256. A plain RGB PNG with no filtering, enough for this one use.
/// </summary>
public static class TerrariumPng
{
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];
    private static readonly uint[] CrcTable = MakeCrcTable();

    public static byte[] Encode(double[] meters, int size)
    {
        var rows = new byte[size * (1 + size * 3)];
        for (var y = 0; y < size; y++)
        {
            var row = y * (1 + size * 3);
            rows[row] = 0; // No filter.
            for (var x = 0; x < size; x++)
            {
                var value = Math.Clamp(meters[y * size + x] + 32768, 0, 65535.996);
                var whole = (int)Math.Floor(value);
                var at = row + 1 + x * 3;
                rows[at] = (byte)(whole >> 8);
                rows[at + 1] = (byte)(whole & 255);
                rows[at + 2] = (byte)Math.Floor((value - whole) * 256);
            }
        }

        using var png = new MemoryStream();
        png.Write(Signature);
        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, size);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), size);
        header[8] = 8; // Bits per channel.
        header[9] = 2; // Red, green, blue.
        Chunk(png, "IHDR", header);
        using (var packed = new MemoryStream())
        {
            using (var zlib = new ZLibStream(packed, CompressionLevel.Fastest, leaveOpen: true)) zlib.Write(rows);
            Chunk(png, "IDAT", packed.ToArray());
        }

        Chunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void Chunk(Stream png, string type, byte[] data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        png.Write(number);
        var typed = new byte[4 + data.Length];
        System.Text.Encoding.ASCII.GetBytes(type, typed);
        data.CopyTo(typed, 4);
        png.Write(typed);
        BinaryPrimitives.WriteUInt32BigEndian(number, Crc(typed));
        png.Write(number);
    }

    /// <summary>The CRC-32 PNG puts after each chunk, over its type and data.</summary>
    private static uint Crc(byte[] bytes)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in bytes) crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (var n = 0u; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }

        return table;
    }
}
