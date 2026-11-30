namespace PositiveRate.Server;

/// <summary>A score from 0 to 100 as the instructor says it, in words: "Eighty-two." The school speaks only lines it knows, so every one is listed.</summary>
public static class SpokenScore
{
    private static readonly string[] Ones = ["Zero", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten",
        "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen"];

    private static readonly string[] Tens = ["", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety"];

    public static IReadOnlyList<string> All { get; } = [.. Enumerable.Range(0, 101).Select(n => $"{Words(n)}.")];

    public static string Line(double score) => $"{Words(Whole(score))}.";

    public static int Whole(double score) => (int)Math.Round(Math.Clamp(score, 0, 100));

    public static string Words(int n) => n switch
    {
        100 => "One hundred",
        < 20 => Ones[n],
        _ when n % 10 == 0 => Tens[n / 10],
        _ => $"{Tens[n / 10]}-{Ones[n % 10].ToLowerInvariant()}",
    };
}
