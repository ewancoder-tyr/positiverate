using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Replay.Tests;

/// <summary>The sim's terrain kept by the square degree and cut into map tiles, with no school around it.</summary>
public sealed class TerrainTilesTests : IDisposable
{
    /// <summary>A square at 38° N 123° W on an 11 × 11 grid, rising 100 m per row north and 1 m per column east.</summary>
    private static readonly short[] Slope = [.. Enumerable.Range(0, 11 * 11).Select(i => (short)(i / 11 * 100 + i % 11))];

    private readonly string _dir = Directory.CreateTempSubdirectory("positiverate-replay").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    [Fact]
    public void A_kept_square_is_on_disk_under_the_sims_name_and_gives_tiles()
    {
        var tiles = new TerrainTiles(new DiskTerrainStore(_dir));

        // Asked for before the square arrives, the tile can't be made, and that is not remembered.
        Assert.Null(tiles.Tile(10, 163, 393));
        Assert.True(tiles.Keep(new TerrainMessage(38, -123, 11, 11, TerrainHeights.Encode(Slope))));

        Assert.True(File.Exists(Path.Combine(_dir, "terrain", "+38-123.terrain")));
        var png = tiles.Tile(10, 163, 393);
        Assert.NotNull(png);
        Assert.Equal([137, 80, 78, 71], png[..4]);
        // Made once and kept: the same bytes again.
        Assert.Same(png, tiles.Tile(10, 163, 393));
    }

    [Fact]
    public void A_tile_too_coarse_off_the_map_or_without_its_square_is_not_made()
    {
        var tiles = new TerrainTiles(new DiskTerrainStore(_dir));
        tiles.Keep(new TerrainMessage(38, -123, 11, 11, TerrainHeights.Encode(Slope)));

        Assert.Null(tiles.Tile(TerrainTiles.MinZoom - 1, 40, 98));
        Assert.Null(tiles.Tile(10, 163, 1 << 10));
        Assert.Null(tiles.Tile(10, 166, 393));
    }

    [Fact]
    public void A_square_that_is_not_sound_is_refused_and_nothing_is_kept()
    {
        var store = new DiskTerrainStore(_dir);
        var tiles = new TerrainTiles(store);

        Assert.False(tiles.Keep(new TerrainMessage(38, -123, 12, 11, TerrainHeights.Encode(Slope))));
        Assert.False(tiles.Keep(new TerrainMessage(90, -123, 11, 11, TerrainHeights.Encode(Slope))));
        Assert.False(tiles.Keep(new TerrainMessage(38, 180, 11, 11, TerrainHeights.Encode(Slope))));

        Assert.False(store.Has(38, -123));
    }

    [Fact]
    public void A_height_inside_a_square_is_read_between_its_grid_points()
    {
        var square = new TerrainSquare(38, -123, 11, 11, Slope);

        Assert.Equal(0, square.HeightAt(38, -123));
        Assert.Equal(1010, square.HeightAt(39, -122));
        Assert.Equal(505, square.HeightAt(38.5, -122.5), 9);
    }

    [Fact]
    public void A_square_comes_back_from_disk_as_it_was_kept()
    {
        var store = new DiskTerrainStore(_dir);
        store.Save(new TerrainSquare(-34, 151, 11, 11, Slope));

        var loaded = new DiskTerrainStore(_dir).Load(-34, 151);

        Assert.True(File.Exists(Path.Combine(_dir, "terrain", "-34+151.terrain")));
        Assert.Equal(Slope, loaded!.Meters);
        Assert.Equal((11, 11), (loaded.Width, loaded.Height));
        Assert.Null(store.Load(0, 0));
    }
}
