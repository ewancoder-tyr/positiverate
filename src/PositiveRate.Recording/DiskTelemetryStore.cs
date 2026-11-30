using System.IO.Compression;
using System.Text;
using System.Text.Json;
using PositiveRate.Protocol;

namespace PositiveRate.Recording;

/// <summary>One gzip-compressed file per flight: a header line, then one JSON sample per line.</summary>
public sealed class DiskTelemetryStore(string dataDir) : ITelemetryStore
{
    /// <summary>An hour of flight is some tens of megabytes compressed. Nothing a student flew comes near this.</summary>
    public const long MaxKeptBytes = 1024L * 1024 * 1024;

    private static readonly byte[] SimTimeProperty = "simTimeS"u8.ToArray();

    private readonly string _dir = Path.Combine(dataDir, "telemetry");

    private string PathFor(string flightId) => Path.Combine(_dir, flightId + ".jsonl.gz");

    public ITelemetryWriter OpenWriter(string flightId, RecordingHeader header)
    {
        Directory.CreateDirectory(_dir);
        return new Writer(PathFor(flightId), header);
    }

    public void Delete(string flightId) => File.Delete(PathFor(flightId));

    public bool Exists(string flightId) => File.Exists(PathFor(flightId));

    public long Size(string flightId) => File.Exists(PathFor(flightId)) ? new FileInfo(PathFor(flightId)).Length : 0;

    // The flight may be open for writing right now: what has been flushed is copied.
    public Stream? OpenKept(string flightId) =>
        File.Exists(PathFor(flightId)) ? new FileStream(PathFor(flightId), FileMode.Open, FileAccess.Read, FileShare.ReadWrite) : null;

    public bool CopyStretch(FlightStretch stretch, Stream into)
    {
        using var lines = Lines(stretch.FlightId).GetEnumerator();
        if (!lines.MoveNext()) return false;

        using var writer = new StreamWriter(new GZipStream(into, CompressionLevel.Optimal, leaveOpen: true), new UTF8Encoding(false));
        writer.WriteLine(lines.Current);
        while (lines.MoveNext())
        {
            try
            {
                // Copied as written, never read into a sample: a field this program doesn't know stays in the copy.
                if (SimTime(Encoding.UTF8.GetBytes(lines.Current)) is { } t && t > stretch.AfterSimS && t <= stretch.UntilSimS) writer.WriteLine(lines.Current);
            }
            catch (JsonException)
            {
                break; // A flight still being written can end mid-line.
            }
        }

        return true;
    }

    public void RestoreKept(string flightId, Stream kept)
    {
        if (File.Exists(PathFor(flightId))) return;

        Directory.CreateDirectory(_dir);
        // Written aside first, so a copy cut short never stands for the flight.
        var partial = PathFor(flightId) + ".partial";
        var whole = false;
        try
        {
            using var file = new FileStream(partial, FileMode.Create, FileAccess.Write);
            var buffer = new byte[81920];
            int read;
            while ((read = kept.Read(buffer)) > 0)
            {
                // Counted while writing: a backup's entry can unpack to far more than it weighs.
                if (file.Length + read > MaxKeptBytes) throw new InvalidDataException("A flight's telemetry is larger than a recording can be.");
                file.Write(buffer, 0, read);
            }

            whole = true;
        }
        finally
        {
            if (!whole) File.Delete(partial);
        }

        File.Move(partial, PathFor(flightId));
    }

    public RecordingHeader? ReadHeader(string flightId) =>
        Lines(flightId).FirstOrDefault() is { } first ? JsonSerializer.Deserialize<RecordingHeader>(first, ProtocolInfo.Json) : null;

    public IReadOnlyList<TelemetrySample> Read(string flightId, double afterSimS = double.NegativeInfinity, double untilSimS = double.PositiveInfinity)
    {
        var samples = new List<TelemetrySample>();
        foreach (var line in Lines(flightId).Skip(1))
        {
            try
            {
                // Most of a long flight lies outside one exercise, so the time is read on its own before the whole sample is.
                var bytes = Encoding.UTF8.GetBytes(line);
                if (SimTime(bytes) is not { } t || t <= afterSimS || t > untilSimS) continue;

                samples.Add(JsonSerializer.Deserialize<TelemetrySample>(bytes, ProtocolInfo.Json)!);
            }
            catch (JsonException)
            {
                break; // A flight still being written can end mid-line.
            }
        }

        return samples;
    }

    private static double? SimTime(ReadOnlySpan<byte> json)
    {
        var reader = new Utf8JsonReader(json);
        while (reader.Read())
        {
            if (reader.CurrentDepth == 1 && reader.TokenType == JsonTokenType.PropertyName && reader.ValueTextEquals(SimTimeProperty))
                return reader.Read() ? reader.GetDouble() : null;
            if (reader.CurrentDepth == 1 && reader.TokenType == JsonTokenType.PropertyName) reader.Skip();
        }

        return null;
    }

    private IEnumerable<string> Lines(string flightId)
    {
        if (!File.Exists(PathFor(flightId))) yield break;

        using var file = new FileStream(PathFor(flightId), FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        while (NextLine(reader) is { } line) yield return line;
    }

    private static string? NextLine(StreamReader reader)
    {
        try
        {
            return reader.ReadLine();
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            // A flight still being written has no gzip trailer yet. Everything flushed so far is good.
            return null;
        }
    }

    private sealed class Writer : ITelemetryWriter
    {
        private readonly StreamWriter _writer;

        public Writer(string path, RecordingHeader header)
        {
            var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
            _writer = new StreamWriter(new GZipStream(file, CompressionLevel.Optimal), new UTF8Encoding(false));
            _writer.WriteLine(JsonSerializer.Serialize(header, ProtocolInfo.Json));
        }

        public void Append(TelemetrySample sample) => _writer.WriteLine(JsonSerializer.Serialize(sample, ProtocolInfo.Json));

        public void Flush() => _writer.Flush();

        public void Dispose() => _writer.Dispose();
    }
}
