namespace PositiveRate.Replay;

/// <summary>
/// The sim's ground heights, a square degree at a time, as connectors sent them. Shared by everyone: it is the land, not anyone's
/// record. Kept for good, so a replay shows the sim's land even after the sim is gone.
/// </summary>
public interface ITerrainStore
{
    bool Has(int southDeg, int westDeg);

    /// <summary>A square already kept is left as it is.</summary>
    void Save(TerrainSquare square);

    TerrainSquare? Load(int southDeg, int westDeg);
}

/// <summary>Whole meters on a grid that includes both edges of the square, south row first, west to east within a row.</summary>
public sealed record TerrainSquare(int SouthDeg, int WestDeg, int Width, int Height, short[] Meters)
{
    /// <summary>Interpolated between grid points.</summary>
    public double HeightAt(double latDeg, double lonDeg)
    {
        var x = Math.Clamp((lonDeg - WestDeg) * (Width - 1), 0, Width - 1);
        var y = Math.Clamp((latDeg - SouthDeg) * (Height - 1), 0, Height - 1);
        var x0 = Math.Min((int)x, Width - 2);
        var y0 = Math.Min((int)y, Height - 2);
        double fx = x - x0, fy = y - y0;
        double At(int col, int row) => Meters[row * Width + col];
        var south = At(x0, y0) * (1 - fx) + At(x0 + 1, y0) * fx;
        var north = At(x0, y0 + 1) * (1 - fx) + At(x0 + 1, y0 + 1) * fx;
        return south * (1 - fy) + north * fy;
    }
}
