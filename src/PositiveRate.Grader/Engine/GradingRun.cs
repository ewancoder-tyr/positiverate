using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>
/// One try at an exercise, or at one part of it (<see cref="ExerciseSpec.ForPart"/>), graded as it is flown.
/// Deterministic and without I/O: the same samples, exercise, strictness, and skips always give the same grade,
/// whether they arrive live or are read back from a recording.
/// </summary>
public sealed class GradingRun
{
    private static readonly TelemetryField Pitch = TelemetryField.Get("pitchDeg");

    private readonly ExerciseSpec _spec;
    private readonly Strictness _strictness;
    private readonly IReadOnlyList<StepSkip>? _skips;
    private readonly List<TelemetrySample> _samples = [];
    private readonly IntegrityTracker _integrity;
    private readonly List<SequenceRun> _sequences = [];

    public GradingRun(ExerciseSpec spec, Strictness strictness, IReadOnlyList<StepSkip>? skips = null)
    {
        _spec = spec;
        _strictness = strictness;
        _skips = skips;
        _integrity = new IntegrityTracker(spec);
    }

    public void Add(TelemetrySample sample)
    {
        _integrity.Add(sample);
        // The first samples of a connection can arrive before the sim has sent every value. Without an attitude they are no use.
        if (Pitch.Read(sample) is not null) _samples.Add(sample);
    }

    public GradeResult Result()
    {
        var tasks = TaskResults();
        var doneAt = tasks.All(t => t.Status == TaskProgress.Complete) ? tasks.Max(t => t.EndS) : null;
        var integrity = _integrity.Result(doneAt);
        var passed = integrity.Valid && tasks.All(t => t.Passed);
        // An opening task sets the flight up. It has to be done, and it earns nothing.
        var scored = tasks.Where(t => !_spec.Tasks.First(s => s.Id == t.TaskId).Opening).ToList();
        var score = integrity.Valid && scored.Count > 0 ? Rounding.ToTenth(scored.Average(t => t.Score)) : 0;
        return new GradeResult(
            _spec.ExerciseId, _spec.SyllabusVersion, ExerciseGrader.Version, _strictness.Name, _strictness.Multipliers,
            passed, score, integrity, tasks, Slips: _strictness.Slips, Level: _strictness.Level);
    }

    /// <summary>
    /// What the checks of the task in hand allow right now, each as a target missed a margin before its graded limit:
    /// what the instructor cues from. Read after <see cref="Result"/>, which takes the run forward.
    /// </summary>
    /// <param name="heldSeconds">A step held at least this long is one where the reading at its end is the reading of the hold.</param>
    public IReadOnlyList<GoalStatus> Watched(double heldSeconds) =>
        _sequences.Count > 0 && !_sequences[^1].Finished ? _sequences[^1].Watched(_samples, _strictness, heldSeconds) : [];

    /// <summary>The tasks are flown in order: each begins at the sample after the one before it ended.</summary>
    private List<TaskResult> TaskResults()
    {
        // The task in hand first: it may finish with the samples that have come in since, which is what lets the next one begin.
        if (_sequences.Count > 0) _sequences[^1].Advance(_samples);
        while (_sequences.Count < _spec.Tasks.Count)
        {
            if (_sequences.Count > 0 && !_sequences[^1].Finished) break;

            var i = _sequences.Count;
            var previous = i == 0 ? null : _sequences[^1];
            _sequences.Add(new SequenceRun(_spec.Tasks[i], previous?.End ?? 0, _skips, AfterOpening(_spec, i), _strictness.Slips, PauseAfter(_spec, i, previous)));
            _sequences[^1].Advance(_samples);
        }

        return _spec.Tasks.Select((task, i) => i < _sequences.Count ? _sequences[i].Result(_samples, _strictness) : TaskResult.NotPerformed(task.Id)).ToList();
    }

    internal static bool AfterOpening(ExerciseSpec spec, int task) => task > 0 && spec.Tasks[task - 1].Opening;

    /// <summary>The ungraded pause between an opening task the student flew and the first call of the task after it. None after a skipped opening: the student asked to go on.</summary>
    public const double OpeningPauseSeconds = 5;

    internal static double PauseAfter(ExerciseSpec spec, int task, SequenceRun? previous) =>
        AfterOpening(spec, task) && previous is { LastSkipped: false } ? OpeningPauseSeconds : 0;

    internal List<TelemetrySample> Samples => _samples;
}
