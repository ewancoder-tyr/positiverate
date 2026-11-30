using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>
/// The failures of one try at a part. What fails and when are picked as the try begins,
/// so neither depends on how the try is flown. Each failure is given once.
/// </summary>
internal sealed class FailureSchedule
{
    private readonly List<Planned> _waiting;

    public FailureSchedule(ExerciseSpec part, Random random)
    {
        _waiting = part.Tasks.SelectMany(task => task.Failures.Select(f => new Planned(
            task.Id,
            f.Step,
            f.AfterSeconds + random.NextDouble() * Math.Max(0, (f.UpToSeconds ?? f.AfterSeconds) - f.AfterSeconds),
            f.Systems[random.Next(f.Systems.Count)]))).ToList();
    }

    /// <summary>The systems to fail now, by the step being flown and how long ago it was called.</summary>
    public IReadOnlyList<SimSystem> Due(GradeResult grade)
    {
        if (_waiting.Count == 0) return [];

        var due = _waiting.Where(p => grade.Tasks.Any(t => t.TaskId == p.TaskId && t.Current is { Ahead: false } step && step.StepId == p.StepId && step.ElapsedS >= p.AfterS)).ToList();
        _waiting.RemoveAll(due.Contains);
        return due.Select(p => p.System).ToList();
    }

    private sealed record Planned(string TaskId, string StepId, double AfterS, SimSystem System);
}
