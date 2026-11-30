using System.Text.Json;
using System.Text.Json.Serialization;

namespace PositiveRate.Grader;

/// <summary>Writes an enum as lower-case words joined by hyphens: NotChecked is "not-checked".</summary>
public sealed class KebabEnumConverter<T>() : JsonStringEnumConverter<T>(JsonNamingPolicy.KebabCaseLower, allowIntegerValues: false)
    where T : struct, Enum;

[JsonConverter(typeof(KebabEnumConverter<CheckStatus>))]
public enum CheckStatus
{
    Pass,
    Fail,
    /// <summary>The aircraft doesn't report the field, the step was skipped, or the check only records what happened.</summary>
    NotChecked,
    /// <summary>The student confirms it in the debrief.</summary>
    Manual,
    /// <summary>
    /// Missed its limit, but within the wider one the check allows a pass with (<see cref="CheckSpec.Relaxed"/>): it does not fail the task,
    /// and it is shown apart, as a note on a pass. A check ride uses it, so one small miss early on does not lose a long flight.
    /// </summary>
    Noted,
}

[JsonConverter(typeof(KebabEnumConverter<TaskProgress>))]
public enum TaskProgress
{
    NotPerformed,
    Unfinished,
    Complete,
}

public sealed record CheckResult(string Id, string Label, string Expected, string Actual, CheckStatus Status, double? Score);

public sealed record ChartRefLine(string Field, double Value, string Label);

public sealed record ChartMarkLine(string? Field, double T, string Label);

/// <summary>
/// One condition of the step being flown, at the latest sample. For "steady", Actual is how far the field has moved since the held stretch began.
/// An aim is shown and graded but doesn't hold the step up. Throughout marks an aim that belongs to the whole task.
/// </summary>
public sealed record GoalStatus(string Field, string Op, double Value, double? Tol, double? Actual, bool Met, bool Aim = false, bool Throughout = false);

/// <summary>
/// How far the student is into the step being flown: how long its conditions have held, and how long it has been called for.
/// Ahead marks a step not called for yet, whose line waits for its announce targets: its readings are shown, and nothing is judged.
/// </summary>
public sealed record StepProgress(string StepId, double HeldS, double HoldSeconds, double ElapsedS, double? MinSeconds, IReadOnlyList<GoalStatus> Goals, bool Ahead = false);

public sealed record TaskResult(
    string TaskId,
    TaskProgress Status,
    bool Passed,
    double Score,
    double? StartS,
    double? EndS,
    IReadOnlyList<string> Milestones,
    IReadOnlyList<ChartRefLine> Refs,
    IReadOnlyList<ChartMarkLine> Marks,
    IReadOnlyList<CheckResult> Checks,
    StepProgress? Current = null,
    // How many times the student left the targets of a hold that had begun, excused or not. Not counted in a shared opening task.
    int Lapses = 0,
    // The task waits this long more before it begins: the pause after the opening task, in which the student holds what was just established.
    double? StartsInS = null)
{
    public static TaskResult NotPerformed(string taskId) => new(taskId, TaskProgress.NotPerformed, false, 0, null, null, [], [], [], []);
}

public sealed record Integrity(bool Valid, IReadOnlyList<string> Issues, IReadOnlyList<string>? Notes = null);

public sealed record GradeResult(
    string ExerciseId,
    int SyllabusVersion,
    string GraderVersion,
    string Strictness,
    IReadOnlyDictionary<string, double> Multipliers,
    bool Passed,
    double Score,
    Integrity Integrity,
    IReadOnlyList<TaskResult> Tasks,
    IReadOnlyList<TryResult>? Tries = null,
    bool Slips = true,
    // How each part of the exercise stands in this recording. Null on the grade of a single try.
    IReadOnlyList<PartResult>? Parts = null,
    // The step of the mastery ladder: for one try, the level it was flown at, which tightened every limit by Strictness.LevelFactor;
    // for a recording, the level its result stands at (RecordingGrader.Combine).
    int Level = 1);

/// <summary>T is the sim time at which the try began. The first try of a recording is the first in the list.</summary>
public sealed record TryStart(double T, string PartId, int Level = 1);

/// <summary>One part of the exercise across a recording's tries: BestTry is the number of the try it is graded on, null when the part wasn't flown.</summary>
public sealed record PartResult(string PartId, int? BestTry, bool Passed, double Score, int Tries);

/// <summary>Moves a grade along the time axis, for showing sittings of one recording one after another: every sim time in it shifts by the same amount.</summary>
public static class GradeTimes
{
    public static TryResult Shifted(this TryResult t, double by, int number) => t with
    {
        Number = number,
        StartS = t.StartS + by,
        EndS = t.EndS + by,
        Grade = t.Grade.Shifted(by),
        PossibleRepeats = t.PossibleRepeats.Select(r => r with { StartS = r.StartS + by, EndS = r.EndS + by }).ToList(),
    };

    public static GradeResult Shifted(this GradeResult grade, double by) => grade with
    {
        Tasks = grade.Tasks.Select(t => t with { StartS = t.StartS + by, EndS = t.EndS + by, Marks = t.Marks.Select(m => m with { T = m.T + by }).ToList() }).ToList(),
    };
}

/// <summary>What looks like another run of the maneuver inside one try. Found automatically, so it's only a hint and never graded.</summary>
public sealed record DetectedRepeat(double StartS, double EndS, bool Passed, double Score);

/// <summary>One stretch of a recording, flown at one part and one level. Number is 1 for the first.</summary>
public sealed record TryResult(int Number, double StartS, double EndS, GradeResult Grade, IReadOnlyList<DetectedRepeat> PossibleRepeats, string PartId = PartSpec.Whole);

/// <summary>A grade with a check passed only within its relaxed limits (<see cref="CheckStatus.Noted"/>): a pass with notes, never a flawless one.</summary>
public static class GradeNotes
{
    public static bool Any(GradeResult grade) => grade.Tasks.Any(t => t.Checks.Any(c => c.Status == CheckStatus.Noted));
}
