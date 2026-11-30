namespace PositiveRate.Server;

/// <summary>
/// What the instructor says when a Practice tab drill ends and starts again: its score in words, and "Again."
/// The school speaks only lines it knows, so every score from 0 to 100 is listed.
/// </summary>
public static class DrillScore
{
    private const string Again = "Again.";

    public static IReadOnlyList<string> All { get; } = [.. Enumerable.Range(0, 101).Select(Said), Again];

    /// <param name="score">Null when the try doesn't count: then only "Again."</param>
    public static string Line(double? score) => score is { } s ? Said(SpokenScore.Whole(s)) : Again;

    private static string Said(int score) => $"{SpokenScore.Words(score)}. {Again}";
}
