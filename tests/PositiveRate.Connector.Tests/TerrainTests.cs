using System.Buffers.Binary;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using PositiveRate.Connector;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Connector.Tests;

/// <summary>The sim's ground heights: read from X-Plane's scenery files, and sent to the server a square degree at a time.</summary>
public class TerrainTests
{
    [Fact]
    public void Reads_the_elevation_raster_by_its_name_with_its_scale_and_offset_south_row_first()
    {
        // Two rasters, as in X-Plane's files: another layer first, then elevation, so the reader must go by name and not by place.
        var dsf = Dsf(["soundscape", "elevation"], [Raster(2, 2, 1, 1, [9, 9, 9, 9]), Raster(3, 2, 2, 10, [0, 1, 2, -3, 4, 5])]);

        var grid = DsfElevation.Read(dsf, 38, -123);

        Assert.NotNull(grid);
        Assert.Equal((38, -123, 3, 2), (grid.SouthDeg, grid.WestDeg, grid.Width, grid.Height));
        Assert.Equal([10, 12, 14, 4, 18, 20], grid.Meters);
    }

    [Fact]
    public void Has_nothing_for_a_file_without_elevation_or_that_is_not_a_scenery_file()
    {
        Assert.Null(DsfElevation.Read(Dsf(["soundscape"], [Raster(2, 2, 1, 0, [1, 2, 3, 4])]), 0, 0));
        Assert.Null(DsfElevation.Read(Encoding.ASCII.GetBytes("7z this is not a DSF at all, just some bytes"), 0, 0));
    }

    [Theory]
    [InlineData(38, -123, "+30-130/+38-123.dsf")]
    [InlineData(-34, 18, "-40+010/-34+018.dsf")]
    [InlineData(5, -1, "+00-010/+05-001.dsf")]
    public void Names_the_scenery_file_of_a_square_as_x_plane_does(int south, int west, string expected) =>
        Assert.Equal(expected.Replace('/', Path.DirectorySeparatorChar), XPlaneTerrain.FileOf(south, west));

    [Fact]
    public void Heights_survive_the_trip_and_a_wrong_count_is_refused()
    {
        short[] meters = [-2, 0, 417, 1431, short.MaxValue, short.MinValue];
        var text = TerrainHeights.Encode(meters);

        Assert.Equal(meters, TerrainHeights.Decode(text, meters.Length));
        Assert.Null(TerrainHeights.Decode(text, meters.Length - 1));
        Assert.Null(TerrainHeights.Decode(text, meters.Length + 1));
        Assert.Null(TerrainHeights.Decode("not base 64!", 4));
    }

    [Fact]
    public void Looks_at_the_eight_squares_around_wrapping_at_the_date_line_and_stopping_at_the_pole()
    {
        Assert.Equal((10, 179), TerrainFeed.Around(10, 179).First());
        Assert.Contains((10, -180), TerrainFeed.Around(10, 179));
        Assert.Equal(9, TerrainFeed.Around(10, 179).Count());
        Assert.DoesNotContain(TerrainFeed.Around(89, 0), s => s.South > 89);
        Assert.Equal(6, TerrainFeed.Around(89, 0).Count());
    }

    [Fact]
    public async Task Sends_the_square_below_first_then_its_neighbors_each_once_and_skips_what_the_sim_has_not()
    {
        var sent = new List<TerrainMessage>();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        // Open sea to the south has no scenery file.
        var source = new FakeTerrain(square => square.South < 38 ? null : new ElevationGrid(square.South, square.West, 2, 2, [1, 2, 3, 4]));
        var feed = new TerrainFeed(source, (message, _) => { lock (sent) sent.Add((TerrainMessage)message); return Task.CompletedTask; }, NullLogger.Instance);
        var running = feed.RunAsync(cts.Token);

        feed.Notice(38.5, -122.5);
        feed.Notice(38.6, -122.4); // The same square: nothing new.
        await Until(() => source.Asked == 9);
        feed.Notice(38.5, -121.5); // One square east: only the three new ones beyond.
        await Until(() => source.Asked == 12);
        await Until(() => { lock (sent) return sent.Count == 8; });

        await cts.CancelAsync();
        await running;
        Assert.Equal((38, -123), (sent[0].SouthDeg, sent[0].WestDeg));
        Assert.Equal(8, sent.Select(m => (m.SouthDeg, m.WestDeg)).Distinct().Count());
        Assert.All(sent, m => Assert.True(m.SouthDeg >= 38));
        Assert.Equal([1, 2, 3, 4], TerrainHeights.Decode(sent[0].Heights, 4));
    }

    private static async Task Until(Func<bool> condition)
    {
        for (var i = 0; i < 400 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition());
    }

    private sealed class FakeTerrain(Func<(int South, int West), ElevationGrid?> heights) : ITerrainSource
    {
        private int _asked;

        public int Asked => Volatile.Read(ref _asked);

        public Task<ElevationGrid?> ReadAsync(int southDeg, int westDeg, CancellationToken ct)
        {
            Interlocked.Increment(ref _asked);
            return Task.FromResult(heights((southDeg, westDeg)));
        }
    }

    /// <summary>A raster's info and data, signed 16-bit.</summary>
    private static (byte[] Info, byte[] Data) Raster(int width, int height, float scale, float offset, short[] values)
    {
        var info = new byte[20];
        info[0] = 1;
        info[1] = 2;
        BinaryPrimitives.WriteUInt16LittleEndian(info.AsSpan(2), 5); // Signed numbers, as X-Plane writes elevation.
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(4), width);
        BinaryPrimitives.WriteInt32LittleEndian(info.AsSpan(8), height);
        BinaryPrimitives.WriteSingleLittleEndian(info.AsSpan(12), scale);
        BinaryPrimitives.WriteSingleLittleEndian(info.AsSpan(16), offset);
        var data = new byte[values.Length * 2];
        for (var i = 0; i < values.Length; i++) BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * 2), values[i]);
        return (info, data);
    }

    /// <summary>A DSF with only what the reader looks at: the raster names, and the rasters.</summary>
    private static byte[] Dsf(string[] names, (byte[] Info, byte[] Data)[] rasters)
    {
        var demn = Atom("DEMN", Encoding.ASCII.GetBytes(string.Concat(names.Select(n => n + "\0"))));
        var dems = Atom("DEMS", [.. rasters.SelectMany(r => Atom("DEMI", r.Info).Concat(Atom("DEMD", r.Data)))]);
        var version = new byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(version, 1);
        return [.. Encoding.ASCII.GetBytes("XPLNEDSF"), .. version, .. Atom("HEAD", []), .. Atom("DEFN", demn), .. dems, .. new byte[16]];
    }

    private static byte[] Atom(string id, byte[] body)
    {
        var header = new byte[8];
        Encoding.ASCII.GetBytes(new string(id.Reverse().ToArray()), header);
        BinaryPrimitives.WriteInt32LittleEndian(header.AsSpan(4), body.Length + 8);
        return [.. header, .. body];
    }
}
