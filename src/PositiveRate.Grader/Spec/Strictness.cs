namespace PositiveRate.Grader;

/// <summary>How strictly limits apply. A multiplier above 1 is more forgiving.</summary>
/// <param name="Slips">A hold that has begun survives a moment outside its targets. Off, any moment outside starts the hold again.</param>
/// <param name="Level">1 to 5 on the mastery ladder. Each level above the first tightens the scaled limits further.</param>
public sealed record Strictness(string Name, IReadOnlyDictionary<string, double> Multipliers, bool Slips = true, int Level = 1)
{
    public const int TopLevel = 5;

    /// <summary>Level 1 is the syllabus as written, the top level is twice as tight.</summary>
    public static double LevelFactor(int level) => level switch
    {
        <= 1 => 1,
        2 => 0.9,
        3 => 0.8,
        4 => 0.7,
        _ => 0.5,
    };

    /// <summary>How long a slip outside a step's targets may last without starting its hold again.</summary>
    public const double SlipSeconds = 3;

    public static readonly Strictness Standard = new("Standard", new Dictionary<string, double>());

    public double For(string? category) =>
        (category is not null && Multipliers.TryGetValue(category, out var m) && m > 0 ? m : 1) * LevelFactor(Level);
}

/// <summary>The student moved past a step by hand at this sim time, because detection missed it.</summary>
public sealed record StepSkip(string TaskId, string StepId, double T);
