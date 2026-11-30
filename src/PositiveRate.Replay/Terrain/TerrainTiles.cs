using PositiveRate.Protocol;

namespace PositiveRate.Replay;

/// <summary>
/// The sim's terrain as the replay asks for it: the map's tiles (zoom/x/y, Web Mercator) as Terrarium PNGs cut from the kept squares.
/// A tile some part of which has no kept square is not made, and the replay then takes the online heights for it.
/// </summary>
public sealed class TerrainTiles(ITerrainStore store)
{
    /// <summary>Coarser tiles cover dozens of squares: the far horizon, where the online heights do as well.</summary>
    public const int MinZoom = 8;
    public const int Size = 256;
    private const int KeptSquares = 12;
    private const int KeptTiles = 256;

    private readonly Lru<(int, int), TerrainSquare?> _squares = new(KeptSquares);
    private readonly Lru<(int, int, int), byte[]?> _tiles = new(KeptTiles);
    private readonly Lock _lock = new();

    /// <summary>Keeps a square a connector sent, unless it is already kept. False when it was refused as unsound.</summary>
    public bool Keep(TerrainMessage message)
    {
        if (message.SouthDeg is < -90 or > 89 || message.WestDeg is < -180 or > 179 || message.Width < 2 || message.Height < 2) return false;
        if (store.Has(message.SouthDeg, message.WestDeg)) return true;
        // The size comes from the wire: multiplied as int, a hostile pair could overflow to a count that passes.
        var count = (long)message.Width * message.Height;
        if (count > int.MaxValue || TerrainHeights.Decode(message.Heights, (int)count) is not { } meters) return false;

        store.Save(new TerrainSquare(message.SouthDeg, message.WestDeg, message.Width, message.Height, meters));
        lock (_lock)
        {
            // Tiles refused before this square arrived may be whole now.
            _squares.Clear();
            _tiles.Clear();
        }

        return true;
    }

    /// <summary>
    /// The tile as a PNG, or null. Pixel i of a row lies at i / 255 across the tile, edge to edge, which is how the replay reads
    /// a tile, so neighboring tiles share their edge heights.
    /// </summary>
    public byte[]? Tile(int z, int x, int y)
    {
        var count = 1 << Math.Min(z, 30);
        if (z < MinZoom || z > 22 || y < 0 || y >= count) return null;
        x = ((x % count) + count) % count;
        lock (_lock)
        {
            if (_tiles.TryGet((z, x, y), out var kept)) return kept;
            var made = Make(z, x, y, count);
            _tiles.Set((z, x, y), made);
            return made;
        }
    }

    private byte[]? Make(int z, int x, int y, int count)
    {
        var meters = new double[Size * Size];
        for (var row = 0; row < Size; row++)
        {
            var lat = Latitude(y + row / (Size - 1.0), count);
            for (var col = 0; col < Size; col++)
            {
                var lon = (x + col / (Size - 1.0)) / count * 360 - 180;
                // A point on a square's north or east edge belongs to the next square too; the grid has that edge, so either serves.
                var south = (int)Math.Floor(lat);
                var west = (int)Math.Floor(lon);
                if (Square(Math.Min(south, 89), Math.Min(west, 179)) is not { } square) return null;
                meters[row * Size + col] = square.HeightAt(lat, lon);
            }
        }

        return TerrariumPng.Encode(meters, Size);
    }

    private TerrainSquare? Square(int south, int west)
    {
        if (_squares.TryGet((south, west), out var kept)) return kept;
        var loaded = store.Load(south, west);
        _squares.Set((south, west), loaded);
        return loaded;
    }

    /// <summary>The latitude of a place given in tiles down from the top of the Web Mercator world.</summary>
    private static double Latitude(double tilesDown, int count) =>
        Math.Atan(Math.Sinh(Math.PI * (1 - 2 * tilesDown / count))) * 180 / Math.PI;

    private sealed class Lru<TKey, TValue>(int capacity) where TKey : notnull
    {
        private readonly Dictionary<TKey, LinkedListNode<(TKey Key, TValue Value)>> _index = [];
        private readonly LinkedList<(TKey Key, TValue Value)> _order = [];

        public bool TryGet(TKey key, out TValue value)
        {
            if (_index.TryGetValue(key, out var node))
            {
                _order.Remove(node);
                _order.AddFirst(node);
                value = node.Value.Value;
                return true;
            }

            value = default!;
            return false;
        }

        public void Set(TKey key, TValue value)
        {
            if (_index.Remove(key, out var old)) _order.Remove(old);
            _index[key] = _order.AddFirst((key, value));
            if (_order.Count <= capacity) return;
            _index.Remove(_order.Last!.Value.Key);
            _order.RemoveLast();
        }

        public void Clear()
        {
            _index.Clear();
            _order.Clear();
        }
    }
}
