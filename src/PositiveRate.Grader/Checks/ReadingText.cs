using System.Globalization;

namespace PositiveRate.Grader;

public static class ReadingText
{
    /// <summary>
    /// The reading with the decimals given, or with as many more (up to three) as it takes to tell it from the bound:
    /// 1.42 beside a limit of 1.35, and 59.96 beside 60, never "1.4" beside "1.4" or "60" beside "60" on a check that failed.
    /// </summary>
    public static string Beside(double value, double bound, int decimals)
    {
        for (var places = decimals; places < 3; places++)
            if (value == bound || Fixed(value, places) != Fixed(bound, places)) return Fixed(value, places);
        return Fixed(value, 3);
    }

    private static string Fixed(double value, int places) => value.ToString("F" + places, CultureInfo.InvariantCulture);
}
