using Xunit;

namespace PositiveRate.Grader.Tests;

public class RoundingTests
{
    [Theory]
    [InlineData(32.15, 32.2)] // The average of 64.3 and 0: Math.Round(32.15, 1) is 32.1 from .NET 11.
    [InlineData(0.25, 0.2)]
    [InlineData(0.35, 0.4)]
    [InlineData(-32.15, -32.2)]
    [InlineData(64.34, 64.3)]
    [InlineData(64.36, 64.4)]
    [InlineData(100, 100)]
    [InlineData(0, 0)]
    public void A_tenth_is_rounded_the_same_on_every_runtime(double value, double expected) =>
        Assert.Equal(expected, Rounding.ToTenth(value));

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(1e300)]
    public void A_value_with_no_decimal_places_is_left_alone(double value) =>
        Assert.Equal(value, Rounding.ToTenth(value));
}
