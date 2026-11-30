using PositiveRate.Grader;

namespace PositiveRate.Server;

/// <summary>What follows a graded try. LessonPassed: the lesson was passed just now.</summary>
public sealed record NextTry(string PartId, int Level, IReadOnlyList<string> Lines, bool LessonPassed);

/// <summary>
/// How a recording goes on once a try ends, so the student never has to ask to be graded. Pure.
/// A failed part is flown again at the same level. A passed part leads to the next part not yet passed at that level;
/// with every part passed, the lesson is passed at that level and starts again from the first part, one level up the mastery ladder.
/// At the top level nothing is judged in sight, so the parts follow one another in order whatever the result, and the debrief tells.
/// </summary>
public static class TryFlow
{
    private const string NotPassed = "Not passed. Once more.";
    private const string NextPart = "Passed. Now the next part.";
    private const string LessonPassed = "Passed. The lesson is passed: end when you like and move on to the next lesson. Flying it again is optional.";
    private const string UnseenNext = "Done. Now the next part.";
    private const string UnseenAgain = "Done. Once more.";
    private const string UnseenFromTop = "Done. Once more, from the first part.";

    private static readonly string[] LevelWords = ["", "one", "two", "three", "four", "five"];

    /// <summary>
    /// The first climb says the lesson is passed and that the student may move on;
    /// every level above is optional practice, and a pass there counts for that level.
    /// </summary>
    private static string LevelUp(int level) => level == 2
        ? "Passed. The lesson is passed: end when you like and move on to the next lesson. Staying is optional. Level two starts now, with tighter limits, and a pass counts for it."
        : $"Passed. Level {LevelWords[level - 1]} is passed. Staying is optional. Level {LevelWords[level]} starts now, with tighter limits.";

    /// <summary>Listed because the school speaks only lines it knows.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        NotPassed, NextPart, LessonPassed, UnseenNext, UnseenAgain, UnseenFromTop,
        .. Enumerable.Range(2, Strictness.TopLevel - 1).Select(LevelUp),
        .. SpokenScore.All,
    ];

    /// <param name="parts">The exercise's parts, in order.</param>
    /// <param name="flown">Every graded try of this recording so far, the one just ended included, each grade carrying the level it was flown at.</param>
    /// <param name="climbs">A passed lesson goes on one level up. Off for a lesson with no ladder, or when the student has hidden it.</param>
    public static NextTry After(IReadOnlyList<string> parts, IReadOnlyList<(string PartId, GradeResult Grade)> flown, string partId, GradeResult grade, bool climbs)
    {
        var level = grade.Level;
        var at = parts.ToList().IndexOf(partId);
        var onward = parts.Skip(at + 1).Concat(parts.Take(at + 1)).ToList();

        if (level >= Strictness.TopLevel)
        {
            var next = onward[0];
            var line = parts.Count == 1 ? UnseenAgain : next == parts[0] ? UnseenFromTop : UnseenNext;
            return new NextTry(next, level, [line], false);
        }

        var score = SpokenScore.Line(grade.Score);
        if (!grade.Passed) return new NextTry(partId, level, [score, NotPassed], false);

        if (onward.FirstOrDefault(p => !PassedAt(flown, p, level)) is { } open) return new NextTry(open, level, [score, NextPart], false);

        return climbs
            ? new NextTry(parts[0], level + 1, [score, LevelUp(level + 1)], true)
            : new NextTry(parts[0], level, [score, LessonPassed], true);
    }

    /// <summary>The highest level at which every part has a pass among these tries. Zero when some part has none.</summary>
    public static int PassedLevel(IReadOnlyList<string> parts, IReadOnlyList<(string PartId, GradeResult Grade)> flown) =>
        parts.Min(p => BestLevel(flown, p));

    /// <summary>The highest level a part was passed at among these tries. Zero when it wasn't.</summary>
    public static int BestLevel(IReadOnlyList<(string PartId, GradeResult Grade)> flown, string partId) =>
        flown.Where(t => t.PartId == partId && t.Grade.Passed).Select(t => t.Grade.Level).DefaultIfEmpty(0).Max();

    private static bool PassedAt(IReadOnlyList<(string PartId, GradeResult Grade)> flown, string partId, int level) => BestLevel(flown, partId) >= level;
}
