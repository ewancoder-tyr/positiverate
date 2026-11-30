using System.Globalization;
using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>
/// One pass through a task's ordered steps. It takes in samples as they arrive and remembers where it is,
/// so following a flight live costs the same per sample however long the flight gets.
/// </summary>
/// <param name="established">The task before this one was the exercise's shared opening, so this one begins with the maneuver already set up.</param>
/// <param name="slips">A hold that has begun survives a moment outside its conditions.</param>
/// <param name="pauseSeconds">
/// How long the task waits before it begins, neither graded nor called: after an opening task, so the student holds the state just established
/// for a moment before the first call. The task starts at the first sample after the pause.
/// </param>
internal sealed class SequenceRun(TaskSpec task, int start, IReadOnlyList<StepSkip>? skips, bool established = false, bool slips = true, double pauseSeconds = 0)
{
    private const double ReferenceSeconds = 1;

    private enum Phase
    {
        /// <summary>The step starts at the next sample to arrive.</summary>
        Next,
        /// <summary>Waiting for the step's announce conditions, before it is called for.</summary>
        Announcing,
        /// <summary>Called for: waiting for its conditions to hold long enough.</summary>
        Called,
    }

    private readonly IReadOnlyList<StepSpec> _steps = task.Steps;
    private readonly List<string> _milestones = [];
    private readonly List<CheckResult> _stepResults = [];
    private readonly List<TelemetrySample> _measured = [];
    private readonly Dictionary<string, TelemetrySample> _stepEnds = [];
    private readonly Dictionary<string, List<TelemetrySample>> _stepSamples = [];

    private int _step;
    private Phase _phase = Phase.Next;
    private int _from = start;
    private int _cursor = start;
    private bool _paused = pauseSeconds > 0;
    private double? _pauseFrom;
    private int _scan;
    private int _announceFrom;
    private int _calledIndex;
    private int _heldFromIndex;
    private double? _heldSince;
    private double? _lapsedSince;
    private TelemetrySample? _heldFrom;
    private bool _outside;
    private int _lapses;

    public bool Finished => _step == _steps.Count;

    /// <summary>The first sample after this task, once it is finished.</summary>
    public int End => _cursor;

    /// <summary>Where the stretch that completed the latest step began: for an opening task, the start of established flight.</summary>
    public int HeldFrom { get; private set; } = start;

    /// <summary>The latest step was skipped by the student, not flown.</summary>
    public bool LastSkipped { get; private set; }

    public void Advance(List<TelemetrySample> samples)
    {
        if (_paused && !PauseOver(samples)) return;

        while (!Finished)
        {
            var step = _steps[_step];
            var skipAt = skips?.FirstOrDefault(s => s.TaskId == task.Id && s.StepId == step.Id)?.T;
            bool Skipped(int index) => skipAt is { } t && samples[index].SimTimeS >= t;

            if (_phase == Phase.Next)
            {
                _announceFrom = _cursor;
                _scan = _cursor;
                _phase = Phase.Announcing;
            }

            if (_phase == Phase.Announcing)
            {
                if (step.Announce.Count > 0)
                {
                    while (_scan < samples.Count && !Skipped(_scan) && !step.Announce.All(c => c.Holds(samples[_scan], Frame(samples[_announceFrom])))) _scan++;
                    if (_scan == samples.Count) return;

                    _milestones.Add("ann:" + step.Id);
                }

                if (_scan == samples.Count) return;

                _calledIndex = _scan;
                _heldFromIndex = _scan;
                _heldSince = null;
                _heldFrom = null;
                _lapsedSince = null;
                _outside = false;
                _phase = Phase.Called;
            }

            var done = -1;
            var skipped = false;
            var frame = Frame(samples[_calledIndex]);
            var calledAt = samples[_calledIndex].SimTimeS;
            for (; _scan < samples.Count && done < 0; _scan++)
            {
                if (Skipped(_scan))
                {
                    (done, skipped) = (_scan, true);
                    break;
                }

                var sample = samples[_scan];
                var t = sample.SimTimeS;
                // A step that waits for the student's word is only ever done by it: the same press that skips a measured step.
                var met = !step.Confirm && (step.Manual || step.Conditions.All(c => c.Holds(sample, frame)));
                if (!met)
                {
                    // Leaving the targets of a hold that has begun is a lapse, whether or not it is excused.
                    if (_heldSince is not null && !_outside) _lapses++;
                    _outside = true;
                    if (!Excused(sample, t)) (_heldSince, _heldFrom, _lapsedSince) = (null, null, null);
                    continue;
                }

                _lapsedSince = null;
                _outside = false;
                if (_heldSince is null) Hold(step.Manual ? calledAt : t);
                // A "steady" field that wanders restarts the held stretch from here.
                else if (step.Conditions.OfType<SteadyCondition>().Any(c => !c.IsSteady(sample, _heldFrom!))) Hold(t);

                var dwelt = step.MinSeconds is not { } min || t - calledAt >= min;
                if (_heldSince is { } since && t - since >= step.HoldSeconds && dwelt && step.Until.All(c => c.Holds(sample, frame))) done = _scan;

                // A short lapse doesn't break a hold that has begun: a moment anywhere, or longer inside the step's own wider limits.
                bool Excused(TelemetrySample at, double now)
                {
                    if (!slips || _heldSince is null) return false;

                    // A slip as long as the hold itself would leave nothing held: a short hold gets a third of its length, and never under a second.
                    var allowed = step.HoldSeconds > 1 ? Math.Min(Strictness.SlipSeconds, Math.Max(1, step.HoldSeconds / 3)) : 0;
                    if (step.Grace is { } grace && grace.Within.All(c => c.Holds(at, frame))) allowed = Math.Max(allowed, grace.Seconds);
                    return allowed > 0 && now - (_lapsedSince ??= now) <= allowed;
                }

                void Hold(double since)
                {
                    _heldSince = since;
                    _heldFromIndex = _scan;
                    _heldFrom = sample;
                }
            }

            if (done < 0) return;

            Complete(step, samples, done, skipped);
        }
    }

    /// <summary>False while the pause before the task lasts.</summary>
    private bool PauseOver(List<TelemetrySample> samples)
    {
        if (_cursor >= samples.Count) return false;

        _pauseFrom ??= samples[_cursor].SimTimeS;
        while (_cursor < samples.Count && samples[_cursor].SimTimeS - _pauseFrom < pauseSeconds) _cursor++;
        if (_cursor == samples.Count) return false;

        (_from, _scan, HeldFrom, _paused) = (_cursor, _cursor, _cursor, false);
        return true;
    }

    private StepFrame Frame(TelemetrySample stepStart) => new(stepStart, _stepEnds);

    private void Complete(StepSpec step, List<TelemetrySample> samples, int done, bool skipped)
    {
        var at = Whole(samples[done].SimTimeS - samples[_from].SimTimeS);
        // The student's press on a step that waits for it is the step being done, not being passed over.
        var confirmed = skipped && step.Confirm;
        skipped &= !confirmed;
        _milestones.Add(step.Id);
        _stepEnds[step.Id] = samples[done];
        HeldFrom = skipped || confirmed ? done : _heldFromIndex;
        LastSkipped = skipped;
        // Only the stretch where the step's conditions held, not the time spent getting there.
        if (step.Measure && !skipped)
        {
            var held = samples.GetRange(_heldFromIndex, done - _heldFromIndex + 1);
            _measured.AddRange(held);
            _stepSamples[step.Id] = held;
        }

        // Conditions on fields the aircraft doesn't report count as met, so the student isn't stranded. A step made only of those was never measured.
        var unmeasured = step.Conditions.Count > 0 && step.Conditions.All(c => c.Field.Read(samples[done]) is null);
        _stepResults.Add(skipped ? new CheckResult(step.Id, step.Text, "Done", $"Skipped by you at {at} s", CheckStatus.NotChecked, null)
            : confirmed ? new CheckResult(step.Id, step.Text, "Confirm it yourself", $"Done by you at {at} s", CheckStatus.Manual, null)
            : step.Manual ? new CheckResult(step.Id, step.Text, "Confirm it yourself", "Not measured", CheckStatus.Manual, null)
            : unmeasured ? new CheckResult(step.Id, step.Text, "Done", "Not reported by this aircraft", CheckStatus.NotChecked, null)
            : new CheckResult(step.Id, step.Text, "Done", $"At {at} s", CheckStatus.Pass, 100));
        _cursor = done + 1;
        _step++;
        _phase = Phase.Next;
    }

    public TaskResult Result(List<TelemetrySample> samples, Strictness strictness)
    {
        if (_paused)
        {
            var left = _pauseFrom is { } from && samples.Count > 0 ? pauseSeconds - (samples[^1].SimTimeS - from) : pauseSeconds;
            return TaskResult.NotPerformed(task.Id) with { StartsInS = Rounding.ToTenth(Math.Max(0, left)) };
        }

        if (_from >= samples.Count) return TaskResult.NotPerformed(task.Id);

        var results = new List<CheckResult>(_stepResults);
        results.AddRange(_steps.Skip(_step).Select(s => new CheckResult(s.Id, s.Text, "Done", "Not reached", CheckStatus.Fail, 0)));

        var end = Math.Min(Math.Max(_from, _cursor - 1), samples.Count - 1);
        var flown = samples.GetRange(_from, end - _from + 1);
        var context = new CheckContext
        {
            Whole = flown,
            WithLeadIn = flown,
            Established = _measured.Count > 0 ? _measured : flown,
            Reference = ReferenceFor(flown),
            Strictness = strictness,
            Began = flown[0],
            Finished = Finished,
            StepEnds = _stepEnds,
            StepSamples = _stepSamples,
        };
        context.Milestones.AddRange(_milestones);
        // Until the first step is done the maneuver hasn't begun, and a check on a few seconds of waiting would pass for nothing.
        var begun = established || _step > 0 || _steps.Count == 0;
        results.AddRange(task.Checks.Select(c => begun ? c.Evaluate(context) : c.NotStarted()));

        var scored = results.Where(c => c.Score is not null).ToList();
        // A task made only of things the student confirms has nothing measured to average: done, it has earned everything it can.
        var score = scored.Count == 0 ? (Finished ? 100 : 0) : Rounding.ToTenth(scored.Average(c => c.Score!.Value));
        return new TaskResult(
            task.Id, Finished ? TaskProgress.Complete : TaskProgress.Unfinished, Finished && results.All(c => c.Status != CheckStatus.Fail), score,
            flown[0].SimTimeS, samples[end].SimTimeS, context.Milestones, context.Refs, context.Marks, results, Current(samples), task.Opening ? 0 : _lapses);
    }

    /// <summary>
    /// Checks that measure change do so from established flight, not from wherever the recording began:
    /// the start of the task when the shared opening came before it, otherwise the moment its first step was done.
    /// </summary>
    private Reference ReferenceFor(List<TelemetrySample> flown)
    {
        var pitch = TelemetryField.Get("pitchDeg");
        var at = !established && _steps.Count > 0 && _stepEnds.TryGetValue(_steps[0].Id, out var first) ? first.SimTimeS : flown[0].SimTimeS;
        var window = flown.Where(s => s.SimTimeS <= at && s.SimTimeS >= at - ReferenceSeconds).ToList();
        if (window.Count == 0) window = flown.TakeWhile(s => s.SimTimeS - flown[0].SimTimeS <= ReferenceSeconds).ToList();
        return new Reference(window, pitch, window.Average(s => s.PitchDeg ?? 0));
    }

    /// <summary>The sample the task's whole-task limits measure change from: the same moment as its checks.</summary>
    private TelemetrySample TaskReference(List<TelemetrySample> samples) =>
        !established && _steps.Count > 0 && _stepEnds.TryGetValue(_steps[0].Id, out var first) ? first : samples[_from];

    /// <summary>
    /// What the task's checks allow right now, for the instructor to watch: each check that is reading this moment, as a target missed a margin
    /// before its graded limit. Nothing before the task has begun or after it is done, and nothing from a check that only records.
    /// </summary>
    /// <param name="heldSeconds">A step held at least this long is one where the reading at its end is the reading of the hold.</param>
    public IReadOnlyList<GoalStatus> Watched(List<TelemetrySample> samples, Strictness strictness, double heldSeconds)
    {
        if (_paused || Finished || _from >= samples.Count || task.Opening) return [];

        var flown = samples.GetRange(_from, samples.Count - _from);
        var step = _steps[_step];
        var holding = _phase == Phase.Called && _heldSince is not null;
        // The hold running now counts as the stretch a measured step will be read over, as it will once the step is done.
        var heldNow = holding && step.Measure ? samples.GetRange(_heldFromIndex, samples.Count - _heldFromIndex) : null;
        var measures = _steps.Any(s => s.Measure);
        // Until the first step is done the task as a whole hasn't begun, and only the hold of that step is read.
        var whole = established || _step > 0 ? flown : [];
        var context = new CheckContext
        {
            Whole = whole,
            WithLeadIn = whole,
            Established = !measures ? whole : heldNow is null ? _measured : [.. _measured, .. heldNow],
            Reference = ReferenceFor(flown),
            Strictness = strictness,
            Began = flown[0],
            Finished = false,
            StepEnds = _stepEnds,
            StepSamples = heldNow is null ? _stepSamples : new Dictionary<string, List<TelemetrySample>>(_stepSamples) { [step.Id] = heldNow },
            Latest = samples[^1],
            HeldStep = holding && step.HoldSeconds >= heldSeconds ? step.Id : null,
        };
        return task.Checks.Where(c => !c.Info).Select(c => c.Watched(context)).OfType<GoalStatus>().ToList();
    }

    private StepProgress? Current(List<TelemetrySample> samples)
    {
        if (Finished || _phase == Phase.Next) return null;

        var step = _steps[_step];
        var latest = samples[^1];
        // Between a step done and the next one's call (a height still to reach), the next one's readings are what the student flies toward.
        if (_phase == Phase.Announcing)
        {
            // Not a sample of this step yet: it begins with the next one to arrive.
            if (_announceFrom >= samples.Count) return null;

            var ahead = Frame(samples[_announceFrom]);
            var readings = step.Conditions.Select(c => c.Progress(latest, ahead, null))
                .Concat(step.Aims.Select(c => c.Progress(latest, ahead, null) with { Aim = true }))
                .Concat(task.Throughout.Select(c => c.Progress(latest, Frame(TaskReference(samples)), null) with { Aim = true, Throughout = true }))
                .ToList();
            return new StepProgress(step.Id, 0, step.HoldSeconds, 0, step.MinSeconds, readings, Ahead: true);
        }

        var frame = Frame(samples[_calledIndex]);
        var calledAt = samples[_calledIndex].SimTimeS;
        var goals = step.Conditions.Select(c => c.Progress(latest, frame, _heldFrom))
            .Concat(step.Aims.Select(c => c.Progress(latest, frame, _heldFrom) with { Aim = true }))
            .Concat(task.Throughout.Select(c => c.Progress(latest, Frame(TaskReference(samples)), null) with { Aim = true, Throughout = true }))
            .ToList();
        var held = _heldSince is { } since ? Math.Max(0, latest.SimTimeS - since) : 0;
        return new StepProgress(step.Id, Rounding.ToTenth(held), step.HoldSeconds, Rounding.ToTenth(latest.SimTimeS - calledAt), step.MinSeconds, goals);
    }

    private static string Whole(double value) => value.ToString("0", CultureInfo.InvariantCulture);
}
