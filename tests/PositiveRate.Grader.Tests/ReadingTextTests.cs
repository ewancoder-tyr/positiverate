using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>A reading on the debrief is never shown equal to the limit it failed: it takes the decimals that tell them apart.</summary>
public class ReadingTextTests
{
    [Theory]
    [InlineData(1.42, 1.35, 1, "1.42")]   // a real touchdown at level 2, shown as "1.4" beside "Under 1.4" before
    [InlineData(1.42, 1.5, 1, "1.4")]
    [InlineData(59.96, 60, 0, "59.96")]
    [InlineData(59.8, 60, 0, "59.8")]
    [InlineData(55.4, 56, 0, "55")]
    [InlineData(60, 60, 0, "60")]
    [InlineData(60.0004, 60, 0, "60.000")]
    public void A_reading_takes_the_decimals_that_tell_it_from_its_bound(double value, double bound, int decimals, string shown) =>
        Assert.Equal(shown, ReadingText.Beside(value, bound, decimals));
}
