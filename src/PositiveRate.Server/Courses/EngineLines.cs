using PositiveRate.Grader;

namespace PositiveRate.Server;

/// <summary>What the instructor says in every course, whatever it teaches: the verdicts and scores of a try, the drill lines, the cues, and the fuel warning.</summary>
public static class EngineLines
{
    public static IReadOnlySet<string> All { get; } =
        new[] { FuelWatch.Prompt }.Concat(ActiveAttempt.Verdicts).Concat(DrillScore.All).Concat(Cues.All).ToHashSet();
}
