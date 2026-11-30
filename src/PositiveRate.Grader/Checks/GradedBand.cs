using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>
/// Where a reading stands against what a check allows, as a target the instructor can cue: missed a margin before the graded limit,
/// so the miss is named while the check can still be saved. The margin is a third of the room the check gives, and never more than
/// the room a correction takes for that quantity (<see cref="Cues.Margin"/>), so it tightens with the limit at every level and strictness.
/// Null for a quantity the instructor has no cue for.
/// </summary>
internal static class GradedBand
{
    private const double Share = 1.0 / 3;

    public static GoalStatus? Around(TelemetryField field, double center, double half, double actual, bool angle = false) =>
        Margin(field, half) is { } margin
            ? Status(field, "near", center, half - margin, actual, Angles.Apart(actual, center, angle) <= half - margin)
            : null;

    /// <summary>The size of the reading is judged, whichever side of zero it is on.</summary>
    public static GoalStatus? AroundSize(TelemetryField field, double size, double half, double actual) =>
        Margin(field, half) is { } margin
            ? Status(field, "absnear", size, half - margin, actual, Math.Abs(Math.Abs(actual) - size) <= half - margin)
            : null;

    public static GoalStatus? WithinOfZero(TelemetryField field, double limit, double actual) =>
        Margin(field, limit) is { } margin ? Status(field, "abs<=", limit - margin, null, actual, Math.Abs(actual) <= limit - margin) : null;

    /// <param name="room">How far the check lets the reading go to reach the ceiling. Null when it doesn't say.</param>
    public static GoalStatus? AtMost(TelemetryField field, double ceiling, double? room, double actual) =>
        Margin(field, room) is { } margin ? Status(field, "<=", ceiling - margin, null, actual, actual <= ceiling - margin) : null;

    public static GoalStatus? AtLeast(TelemetryField field, double floor, double? room, double actual) =>
        Margin(field, room) is { } margin ? Status(field, ">=", floor + margin, null, actual, actual >= floor + margin) : null;

    private static double? Margin(TelemetryField field, double? room) =>
        Cues.Margin(field.Name) is { } most ? (room is { } r ? Math.Min(most, Math.Max(0, r) * Share) : most) : null;

    private static GoalStatus Status(TelemetryField field, string op, double value, double? tol, double actual, bool met) =>
        new(field.Name, op, value, tol, actual, met, Aim: true);
}
