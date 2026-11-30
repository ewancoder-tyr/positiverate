using System.IO.Compression;
using System.Text;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Recording.Tests;

/// <summary>A flight's telemetry on disk: one file that says how to read itself, written as the flight is flown and read in stretches.</summary>
public sealed class FlightFileTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Directory.CreateTempSubdirectory("positiverate-recording").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void A_flight_file_starts_with_a_header_and_can_be_read_in_part_while_it_is_still_being_written()
    {
        var store = new DiskTelemetryStore(_dir);
        var header = new RecordingHeader(RecordingHeader.CurrentFormat, ProtocolInfo.Version, "test", "Cessna", Noon);
        using var writer = store.OpenWriter("f", header);
        foreach (var t in Enumerable.Range(1, 100)) writer.Append(new TelemetrySample { SimTimeS = t, AirspeedKt = 100 + t });
        writer.Flush();

        Assert.Equal(header, store.ReadHeader("f"));
        Assert.Equal(100, store.Read("f").Count);
        var part = store.Read("f", afterSimS: 10, untilSimS: 20);
        Assert.Equal(Enumerable.Range(11, 10).Select(t => (double)t), part.Select(s => s.SimTimeS));
        Assert.Equal(111, part[0].AirspeedKt);
        Assert.Null(store.ReadHeader("missing"));
        Assert.Empty(store.Read("missing"));
    }

    [Fact]
    public void A_file_as_the_first_schools_wrote_it_is_still_read()
    {
        // Format 1, written under protocol 1, exactly as the earliest flights lie on disk. Such files are kept for good.
        Write("old",
            """{"format":1,"protocolVersion":1,"source":"xplane-web-api","aircraft":"Cessna Skyhawk + REP","startedAt":"2026-11-16T06:35:37.0903679+00:00"}""",
            """{"wallTimeMs":1794449268009,"simTimeS":5948.7158203125,"latitudeDeg":40.215696062784545,"airspeedKt":100.74868774414062,"onGround":false,"paused":false,"simRate":1}""",
            """{"wallTimeMs":1794449268109,"simTimeS":5948.8158203125,"airspeedKt":101.5,"onGround":false,"aFieldOfALaterProtocol":3}""");
        var store = new DiskTelemetryStore(_dir);

        var header = store.ReadHeader("old");
        var samples = store.Read("old");

        Assert.Equal(new RecordingHeader(1, 1, "xplane-web-api", "Cessna Skyhawk + REP", DateTimeOffset.Parse("2026-11-16T06:35:37.0903679+00:00", System.Globalization.CultureInfo.InvariantCulture)), header);
        Assert.Equal([5948.7158203125, 5948.8158203125], samples.Select(s => s.SimTimeS));
        Assert.Equal(40.215696062784545, samples[0].LatitudeDeg);
        Assert.Equal(101.5, samples[1].AirspeedKt);
    }

    [Fact]
    public void The_format_of_a_new_file_is_the_one_every_kept_file_has()
    {
        // Raising it means a file an earlier program can't read: keep reading format 1.
        Assert.Equal(1, RecordingHeader.CurrentFormat);
        Assert.Equal(new RecordingHeader(1, ProtocolInfo.Version, "test", null, Noon), RecordingHeader.Of("test", null, Noon));
    }

    [Fact]
    public void A_stretch_is_the_samples_after_its_start_up_to_and_including_its_end()
    {
        var store = new DiskTelemetryStore(_dir);
        using (var recorder = FlightRecorder.Begin(store, "f", "test", "Cessna", Noon))
        {
            foreach (var t in Enumerable.Range(1, 30)) recorder.Take(new TelemetrySample { SimTimeS = t });
        }

        Assert.Equal(Enumerable.Range(11, 10).Select(t => (double)t), store.Read(new FlightStretch("f", 10, 20)).Select(s => s.SimTimeS));
        Assert.Equal(30, store.Read(new FlightStretch("f")).Count);
        Assert.Empty(store.Read(new FlightStretch("another flight")));
    }

    [Fact]
    public void A_recorder_writes_the_flight_out_every_fifty_samples_and_whenever_it_is_asked()
    {
        var store = new DiskTelemetryStore(_dir);
        using var recorder = FlightRecorder.Begin(store, "f", "test", "Cessna", Noon);

        foreach (var t in Enumerable.Range(1, 49)) recorder.Take(new TelemetrySample { SimTimeS = t });
        Assert.Equal(49, recorder.Unflushed);

        recorder.Take(new TelemetrySample { SimTimeS = 50 });
        Assert.Equal(0, recorder.Unflushed);
        Assert.Equal(50, store.Read("f").Count);

        recorder.Take(new TelemetrySample { SimTimeS = 51 });
        recorder.Flush();
        Assert.Equal(0, recorder.Unflushed);
        Assert.Equal(51, store.Read("f").Count);
        Assert.Equal(new RecordingHeader(RecordingHeader.CurrentFormat, ProtocolInfo.Version, "test", "Cessna", Noon), store.ReadHeader("f"));
    }

    [Fact]
    public void A_recorder_that_has_ended_ignores_a_late_flush()
    {
        var store = new DiskTelemetryStore(_dir);
        var recorder = FlightRecorder.Begin(store, "f", "test", null, Noon);
        recorder.Take(new TelemetrySample { SimTimeS = 1 });

        recorder.Dispose();
        recorder.Flush();
        recorder.Dispose();

        Assert.Single(store.Read("f"));
    }

    private void Write(string flightId, params string[] lines)
    {
        Directory.CreateDirectory(Path.Combine(_dir, "telemetry"));
        using var gzip = new GZipStream(File.Create(Path.Combine(_dir, "telemetry", flightId + ".jsonl.gz")), CompressionLevel.Optimal);
        gzip.Write(Encoding.UTF8.GetBytes(string.Join('\n', lines) + "\n"));
    }
}
