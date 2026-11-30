namespace PositiveRate.Grader;

/// <summary>
/// Rounding of scores and seconds to one decimal place, written out so a grade never depends on the runtime:
/// the average of 64.3 and 0 is 32.15 and rounds to 32.2. <c>Math.Round(double, int)</c> gives 32.2 up to .NET 10
/// and 32.1 from .NET 11, which rounds the binary value (a hair under 32.15) instead; converting to
/// <c>decimal</c> changed the same way. Rounding to a whole number is exact arithmetic and the same everywhere.
/// </summary>
public static class Rounding
{
    // Beyond this a double has no decimal places left.
    private const double Largest = 1e15;

    /// <summary>Halves go to the even neighbour: 0.25 gives 0.2 and 0.35 gives 0.4.</summary>
    public static double ToTenth(double value) =>
        Math.Abs(value) < Largest ? Math.Round(value * 10) / 10 : value;
}
