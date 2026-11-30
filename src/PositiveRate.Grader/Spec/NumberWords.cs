namespace PositiveRate.Grader;

/// <summary>A whole number as the instructor's lines write it, so a voice says it plainly: "seventy five", "one hundred five", "two thousand three hundred".</summary>
public static class NumberWords
{
    private static readonly string[] Ones = ["zero", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten",
        "eleven", "twelve", "thirteen", "fourteen", "fifteen", "sixteen", "seventeen", "eighteen", "nineteen"];

    private static readonly string[] Tens = ["", "", "twenty", "thirty", "forty", "fifty", "sixty", "seventy", "eighty", "ninety"];

    /// <param name="n">From 0 to 9999.</param>
    public static string Of(int n)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(n);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(n, 9999);
        if (n < 20) return Ones[n];

        var parts = new List<string>();
        if (n >= 1000) parts.Add($"{Ones[n / 1000]} thousand");
        if (n % 1000 >= 100) parts.Add($"{Ones[n % 1000 / 100]} hundred");
        var rest = n % 100;
        if (rest >= 20)
        {
            parts.Add(Tens[rest / 10]);
            if (rest % 10 > 0) parts.Add(Ones[rest % 10]);
        }
        else if (rest > 0)
        {
            parts.Add(Ones[rest]);
        }

        return string.Join(' ', parts);
    }

    public static string Capitalized(int n) => char.ToUpperInvariant(Of(n)[0]) + Of(n)[1..];
}
