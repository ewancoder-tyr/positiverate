using System.Buffers.Binary;
using System.IO.Compression;
using System.Net;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>The sim's terrain, sent by the connector a square degree at a time and served to the replay as map tiles.</summary>
public class TerrainTests
{
    /// <summary>A square at 38° N 123° W on an 11 × 11 grid, rising 100 m per row north and 1 m per column east, so it is flat between points.</summary>
    private static readonly short[] Slope = [.. Enumerable.Range(0, 11 * 11).Select(i => (short)(i / 11 * 100 + i % 11))];

    private static double SlopeAt(double lat, double lon) => (lat - 38) * 10 * 100 + (lon + 123) * 10;

    [Fact]
    public async Task Terrain_the_connector_sends_is_kept_and_served_as_map_tiles_in_the_terrarium_encoding()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await TestSchool.SendAsync(socket, new TerrainMessage(38, -123, 11, 11, TerrainHeights.Encode(Slope)));

        // Zoom 10 tile 163/393 lies wholly inside the square.
        const int z = 10, x = 163, y = 393;
        Assert.InRange(Lon(x, z), -123, -122);
        Assert.InRange(Lon(x + 1, z), -123, -122);
        Assert.InRange(Lat(y + 1, z), 38, 39);
        Assert.InRange(Lat(y, z), 38, 39);

        HttpResponseMessage? response = null;
        await TestSchool.UntilAsync(async () => (response = await school.Http.GetAsync($"/api/terrain/{z}/{x}/{y}.png")).StatusCode == HttpStatusCode.OK);
        Assert.Equal("image/png", response!.Content.Headers.ContentType?.MediaType);

        var heights = DecodeTerrarium(await response.Content.ReadAsByteArrayAsync());
        // Pixel i lies at i / 255 across the tile, edge to edge.
        foreach (var (col, row) in new[] { (0, 0), (255, 255), (128, 37), (3, 200) })
        {
            var expected = SlopeAt(Lat(y + row / 255.0, z), Lon(x + col / 255.0, z));
            Assert.InRange(heights[row * 256 + col], expected - 0.01, expected + 0.01);
        }

        // Kept on disk, under the name X-Plane gives the square.
        Assert.True(File.Exists(Path.Combine(school.DataDir, "terrain", "+38-123.terrain")));
    }

    [Fact]
    public async Task A_tile_with_no_kept_square_or_too_coarse_is_no_content_so_the_replay_goes_online()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await TestSchool.SendAsync(socket, new TerrainMessage(38, -123, 11, 11, TerrainHeights.Encode(Slope)));
        await TestSchool.UntilAsync(async () => (await school.Http.GetAsync("/api/terrain/10/163/393.png")).StatusCode == HttpStatusCode.OK);

        // Next door to the east, where nothing was sent.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.GetAsync("/api/terrain/10/166/393.png")).StatusCode);
        // Zoom 6 covers dozens of squares.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.GetAsync("/api/terrain/6/10/24.png")).StatusCode);
    }

    [Fact]
    public async Task A_square_whose_heights_do_not_match_its_size_is_refused()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await TestSchool.SendAsync(socket, new TerrainMessage(38, -123, 12, 11, TerrainHeights.Encode(Slope)));
        // A sound square afterwards proves the first was read and dropped, not still on its way.
        await TestSchool.SendAsync(socket, new TerrainMessage(40, -123, 11, 11, TerrainHeights.Encode(Slope)));
        await TestSchool.UntilAsync(() => Task.FromResult(File.Exists(Path.Combine(school.DataDir, "terrain", "+40-123.terrain"))));

        Assert.False(File.Exists(Path.Combine(school.DataDir, "terrain", "+38-123.terrain")));
    }

    private static double Lon(double tileX, int z) => tileX / (1 << z) * 360 - 180;

    private static double Lat(double tileY, int z) => Math.Atan(Math.Sinh(Math.PI * (1 - 2 * tileY / (1 << z)))) * 180 / Math.PI;

    /// <summary>Reads back the PNGs the school writes: 256 × 256 RGB, unfiltered rows, Terrarium heights.</summary>
    private static double[] DecodeTerrarium(byte[] png)
    {
        using var idat = new MemoryStream();
        for (var at = 8; at < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(at));
            var type = System.Text.Encoding.ASCII.GetString(png, at + 4, 4);
            if (type == "IDAT") idat.Write(png, at + 8, length);
            at += 12 + length;
        }

        idat.Position = 0;
        using var zlib = new ZLibStream(idat, CompressionMode.Decompress);
        var rows = new byte[256 * (1 + 256 * 3)];
        zlib.ReadExactly(rows);
        var heights = new double[256 * 256];
        for (var row = 0; row < 256; row++)
        {
            for (var col = 0; col < 256; col++)
            {
                var i = row * (1 + 256 * 3) + 1 + col * 3;
                heights[row * 256 + col] = rows[i] * 256 + rows[i + 1] + rows[i + 2] / 256.0 - 32768;
            }
        }

        return heights;
    }
}
