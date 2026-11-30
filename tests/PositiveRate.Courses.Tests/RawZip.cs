using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace PositiveRate.Courses.Tests;

/// <summary>One entry of a zip written by hand: everything a zip tool decides for itself, said outright.</summary>
/// <param name="Name">The name as the tool writes it, slashes or backslashes, with the closing separator of a folder.</param>
/// <param name="MadeBy">"Version made by": the system in the high byte (0 FAT, 3 Unix), the tool's version in the low byte.</param>
/// <param name="Attributes">The external attributes: DOS attributes in the low byte, the Unix mode in the high half.</param>
/// <param name="Deflate">Compressed, or stored as it is.</param>
/// <param name="Descriptor">Sizes and checksum written after the data (flag bit 3) and left zero in the local header, as a tool writing to a pipe does.</param>
/// <param name="Extra">The extra field, the same in both headers.</param>
public sealed record RawEntry(string Name, byte[] Content, ushort MadeBy, uint Attributes, bool Deflate = true, bool Descriptor = false, byte[]? Extra = null);

/// <summary>
/// Writes a zip byte by byte, header by header, so a test can hold an archive exactly as a tool on another system writes it:
/// the tools themselves can't be run here. Only what those tools use is written: no zip64, no encryption, names in ASCII.
/// </summary>
public static class RawZip
{
    private const ushort DosTime = 0x6000, DosDate = 0x5B76;

    public static MemoryStream Write(params RawEntry[] entries)
    {
        var zip = new MemoryStream();
        var directory = new MemoryStream();
        foreach (var entry in entries)
        {
            var name = Encoding.ASCII.GetBytes(entry.Name);
            var extra = entry.Extra ?? [];
            var data = entry.Deflate ? Deflated(entry.Content) : entry.Content;
            var crc = Crc32(entry.Content);
            var flags = (ushort)(entry.Descriptor ? 0x0008 : 0);
            var method = (ushort)(entry.Deflate ? 8 : 0);
            var needed = (ushort)(entry.Deflate || entry.Name.EndsWith('/') || entry.Name.EndsWith('\\') ? 20 : 10);
            var offset = (uint)zip.Position;

            // The local file header.
            Put(zip, 0x04034b50u, needed, flags, method, DosTime, DosDate);
            Put(zip, entry.Descriptor ? 0u : crc, entry.Descriptor ? 0u : (uint)data.Length, entry.Descriptor ? 0u : (uint)entry.Content.Length);
            Put(zip, (ushort)name.Length, (ushort)extra.Length);
            zip.Write(name);
            zip.Write(extra);
            zip.Write(data);
            if (entry.Descriptor) Put(zip, 0x08074b50u, crc, (uint)data.Length, (uint)entry.Content.Length);

            // Its line in the central directory, which is what a reader goes by.
            Put(directory, 0x02014b50u, entry.MadeBy, needed, flags, method, DosTime, DosDate);
            Put(directory, crc, (uint)data.Length, (uint)entry.Content.Length);
            Put(directory, (ushort)name.Length, (ushort)extra.Length, (ushort)0, (ushort)0, (ushort)0);
            Put(directory, entry.Attributes, offset);
            directory.Write(name);
            directory.Write(extra);
        }

        var start = (uint)zip.Position;
        directory.WriteTo(zip);
        Put(zip, 0x06054b50u, (ushort)0, (ushort)0, (ushort)entries.Length, (ushort)entries.Length);
        Put(zip, (uint)directory.Length, start);
        Put(zip, (ushort)0);
        zip.Position = 0;
        return zip;
    }

    private static void Put(Stream to, params object[] values)
    {
        Span<byte> bytes = stackalloc byte[4];
        foreach (var value in values)
        {
            if (value is ushort two)
            {
                BinaryPrimitives.WriteUInt16LittleEndian(bytes, two);
                to.Write(bytes[..2]);
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes, (uint)value);
                to.Write(bytes);
            }
        }
    }

    private static byte[] Deflated(byte[] content)
    {
        using var stream = new MemoryStream();
        using (var deflate = new DeflateStream(stream, CompressionLevel.Optimal, leaveOpen: true)) deflate.Write(content);
        return stream.ToArray();
    }

    private static uint Crc32(byte[] content)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in content)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
        }

        return ~crc;
    }
}
