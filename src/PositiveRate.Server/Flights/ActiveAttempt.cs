using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>A line the instructor says. InFull: what follows waits for it to end, as a try's result is heard before the next try's first call.</summary>
public sealed record Spoken(string Text, bool InFull = false, bool Cue = false);

/// <summary>
/// A recording in progress. Each try is at one part of the exercise and one mastery level, and every try is graded.
/// When a try ends the next begins as <see cref="TryFlow"/> decides; a Practice tab drill starts the same drill again.
/// A part that fails a system waits for the student to start it again, and so does a lesson just passed when the recording is set to end automatically.
/// Called only by its flight session, always under the session's lock.
/// </summary>
public sealed class ActiveAttempt
{
    public const double AutoEndDelaySeconds = 20;

    /// <summary>Once a second, at 10 samples a second.</summary>
    private const int GradeEverySamples = 10;

    /// <summary>A step shorter than this is a passing moment, not a hold to coach.</summary>
    private const double CoachedHoldSeconds = 5;

    private readonly ExerciseSpec _spec;

    /// <summary>Its level is the one the recording began at. Each try is graded at its own.</summary>
    private readonly Strictness _strictness;

    /// <summary>The instructor names a missed target. Only with help on.</summary>
    private readonly bool _cues;

    /// <summary>
    /// With help, cues are spoken and the in-flight view shows the step's targets, readings, and hold.
    /// Starts off in an unaided exercise. Never on at the top level.
    /// </summary>
    private bool _help;

    /// <summary>A passed lesson goes on one level up the mastery ladder.</summary>
    private readonly bool _climbs;

    /// <summary>Every sample of the recording, across all its tries.</summary>
    private readonly List<TelemetrySample> _samples = [];
    private readonly List<StepSkip> _skips = [];
    private readonly List<TryStart> _tries;

    /// <summary>The tries before the current one, as they stood when the try after them began.</summary>
    private readonly List<(string PartId, GradeResult Grade)> _earlier = [];

    /// <summary>The tries of earlier sittings of the same recording.</summary>
    private readonly List<(string PartId, GradeResult Grade)> _before = [];
    private int _tryFirstSample;
    private bool _autoEnd;

    /// <summary>The exercise cut down to the tasks of the current try's part.</summary>
    private ExerciseSpec _part;

    /// <summary>The mastery level of the current try.</summary>
    private int _level;

    private GradingRun _run;
    private Guidance _guidance;
    private Cues _cuesGiven = new();

    private FailureSchedule _failures;

    /// <summary>A Practice tab drill: each try is followed at once by the same drill.</summary>
    private readonly bool _repeat;

    /// <summary>The step whose hold has begun at least once in this try: only from then on is a missed target worth a word.</summary>
    private string? _heldStep;

    /// <summary>Grade of the current try, not of the whole recording.</summary>
    private GradeResult? _latest;

    /// <summary>How the previous try ended, shown while the next is flown. Null at the top level, where the result waits for the debrief.</summary>
    private LastTry? _last;

    /// <summary>Sim time at which the current try was completed and left waiting. Recording carries on until the student ends it or starts another try.</summary>
    private double? _doneAtS;

    /// <summary>The waiting try passed the lesson, so a recording set to end automatically will end.</summary>
    private bool _lessonPassed;

    /// <exception cref="ConflictException">The exercise has no such part.</exception>
    /// <param name="before">The tries of the sittings this one continues: they count toward how the parts stand.</param>
    public ActiveAttempt(Attempt attempt, ExerciseSpec spec, Strictness strictness, bool autoEnd, string? partId = null, IReadOnlyList<(string PartId, GradeResult Grade)>? before = null, bool cues = false, bool climbs = false, bool repeat = false)
    {
        _repeat = repeat;
        if (before is not null) _before.AddRange(before);
        Attempt = attempt;
        _spec = spec;
        _strictness = strictness;
        _autoEnd = autoEnd;
        _cues = cues;
        _help = !spec.Unaided;
        _climbs = climbs && !repeat && !spec.NoLadder;
        _level = Math.Clamp(strictness.Level, 1, Strictness.TopLevel);
        _part = spec.ForPart(Known(partId ?? spec.Parts[0].Id));
        _tries = [new TryStart(attempt.StartSimS, PartId, _level)];
        _run = new GradingRun(_part, TryStrictness);
        _guidance = new Guidance(_part);
        _failures = new FailureSchedule(_part, Random.Shared);
    }

    public Attempt Attempt { get; }
    public IReadOnlyList<StepSkip> Skips => _skips;
    public IReadOnlyList<TryStart> Tries => _tries;

    private string PartId => _part.Parts[0].Id;

    private Strictness TryStrictness => _strictness with { Level = _level };

    /// <summary>Flown at the top level, nothing is judged in sight: the result waits for the debrief.</summary>
    private bool Unseen => _level >= Strictness.TopLevel;

    private bool Helped => _help && !Unseen;

    private bool Coached => _cues && Helped;

    private IReadOnlyList<string> PartIds => _spec.Parts.Select(p => p.Id).ToList();

    private IEnumerable<StepSkip> SkipsOfThisTry => _skips.Where(s => s.T >= _tries[^1].T);

    /// <summary>Every try of this recording, earlier sittings included, with the current one as it stands.</summary>
    private List<(string PartId, GradeResult Grade)> Flown() =>
        [.. _before, .. _earlier, .. _latest is { } now ? [(PartId, now)] : Array.Empty<(string, GradeResult)>()];

    /// <returns>What the instructor says next, when the grade was read again with this sample. Null when nothing the student sees has changed.</returns>
    public IReadOnlyList<Spoken>? Follow(TelemetrySample sample)
    {
        _samples.Add(sample);
        _run.Add(sample);
        if (_doneAtS is not null || (_samples.Count - _tryFirstSample) % GradeEverySamples != 0) return null;

        var grade = _run.Result();
        _latest = grade;
        IReadOnlyList<Spoken> prompts = [.. _guidance.NewPrompts(grade).Select(text => new Spoken(text))];

        // A new instruction comes first: a cue about the step before it would only talk over it.
        if (prompts.Count == 0 && Cue(grade, sample.SimTimeS) is { } cue) prompts = [new Spoken(cue, Cue: true)];
        var everyStepDone = grade.Tasks.All(t => t.Status == TaskProgress.Complete);
        if (!grade.Passed && !everyStepDone) return prompts;

        if (_repeat)
        {
            // "Eighty-two. Again." The next try opens with the shared level task, so it begins from wherever this one ended.
            var precision = Precision.Of(_part, grade);
            StartNextTry(sample.SimTimeS);
            return [.. prompts, new Spoken(DrillScore.Line(precision), InFull: true)];
        }

        var next = TryFlow.After(PartIds, Flown(), PartId, grade, _climbs);
        _last = Unseen ? null : new LastTry(PartId, _level, grade.Passed, grade.Score, Misses.Of(_part, grade), GradeNotes.Any(grade));
        if (FailsSystems || (_autoEnd && next.LessonPassed))
        {
            _doneAtS = sample.SimTimeS;
            _lessonPassed = next.LessonPassed;
            return [.. prompts, .. Waiting(grade, next).Select(InFull)];
        }

        StartNextTry(sample.SimTimeS, next.PartId, next.Level);
        return [.. prompts, .. next.Lines.Select(InFull)];
    }

    private static Spoken InFull(string text) => new(text, InFull: true);

    /// <summary>Another go at the part fails a system again, so it begins only when the student asks.</summary>
    private bool FailsSystems => _part.Tasks.Any(t => t.Failures.Count > 0);

    /// <summary>What is said about a try that waits for the student.</summary>
    private IReadOnlyList<string> Waiting(GradeResult grade, NextTry next)
    {
        if (Unseen) return [DoneUnseen];
        string verdict = (grade.Passed, next.LessonPassed) switch
        {
            (true, true) => PassedLast,
            (true, false) => PassedGoOn,
            _ => NotPassed,
        };
        return [SpokenScore.Line(grade.Score), verdict];
    }

    /// <summary>Each system is given once. None once the try is done.</summary>
    public IReadOnlyList<SimSystem> FailuresDue() => _doneAtS is not null || _latest is not { } grade ? [] : _failures.Due(grade);

    /// <summary>
    /// The target to fix, once it has been missed for a few seconds. Two kinds are watched: what a check is grading right now, a margin before
    /// its limit, so the word comes while the check can still be saved; and the targets of the step being flown, once its hold has begun.
    /// Never on the shared opening: getting level can take a while.
    /// </summary>
    private string? Cue(GradeResult grade, double simTimeS)
    {
        if (!Coached) return null;

        var goals = _run.Watched(CoachedHoldSeconds).Concat(StepTargets(grade)).ToList();
        if (goals.Count > 0) return _cuesGiven.Next(goals, simTimeS);

        _cuesGiven.Forget();
        return null;
    }

    /// <summary>The targets of the step being flown, when it is a held one whose hold has begun at least once.</summary>
    private IReadOnlyList<GoalStatus> StepTargets(GradeResult grade)
    {
        var task = _part.Tasks.FirstOrDefault(t => grade.Tasks.First(r => r.TaskId == t.Id).Current is not null);
        var current = task is null ? null : grade.Tasks.First(r => r.TaskId == task.Id).Current;
        if (task is null || current is null || task.Opening || current.HoldSeconds < CoachedHoldSeconds) return [];

        var step = $"{task.Id}/{current.StepId}";
        if (current.HeldS > 0) _heldStep = step;
        return _heldStep == step ? current.Goals : [];
    }

    private const string DoneUnseen = "That part is done. You will see how it went in the debrief.";
    private const string PassedGoOn = "That part is passed. Fly it again, or go on to the next part when you are ready.";
    private const string PassedLast = "That part is passed. It was the last one. Fly it again, or end when you are ready.";
    private const string NotPassed = "That part is not passed. Look at the result, then fly it again or go on.";

    /// <summary>Listed because the school speaks only lines it knows.</summary>
    public static IReadOnlyList<string> Verdicts { get; } = [PassedGoOn, PassedLast, NotPassed, DoneUnseen, .. TryFlow.All];

    public bool AutoEndDue(double simTimeS) => _autoEnd && _lessonPassed && _doneAtS is { } doneAt && simTimeS - doneAt >= AutoEndDelaySeconds;

    public void SetAutoEnd(bool enabled, double simTimeS)
    {
        _autoEnd = enabled;
        // Turned on after the try was already done: still give the full delay from now.
        if (enabled && _doneAtS is not null) _doneAtS = simTimeS;
    }

    /// <summary>Grading is the same either way.</summary>
    /// <exception cref="ConflictException">The try is flown at the top level, which is always flown without help.</exception>
    public void SetHelp(bool enabled)
    {
        if (enabled && Unseen) throw new ConflictException($"Level {Strictness.TopLevel} is always flown without help.");
        _help = enabled;
        _cuesGiven.Forget();
    }

    /// <summary>Starts a part over, or another part, inside the same recording, so the replay stays one piece.</summary>
    /// <param name="partId">Null: the part being flown.</param>
    /// <param name="level">Null: the level of the previous try.</param>
    /// <exception cref="ConflictException">Nothing has been flown since the try began, or the exercise has no such part.</exception>
    public void StartNextTry(double simTimeS, string? partId = null, int? level = null)
    {
        var next = Known(partId ?? PartId);
        if (_tryFirstSample == _samples.Count) throw new ConflictException("Another try can't start right now. Give it a moment and press it again.");

        _earlier.Add((PartId, _run.Result()));
        _part = _spec.ForPart(next);
        _level = level ?? _level;
        _tries.Add(new TryStart(simTimeS, next, _level));
        _tryFirstSample = _samples.Count;
        _run = new GradingRun(_part, TryStrictness);
        _guidance = new Guidance(_part);
        _failures = new FailureSchedule(_part, Random.Shared);
        _cuesGiven = new Cues();
        _heldStep = null;
        _latest = null;
        _doneAtS = null;
        _lessonPassed = false;
    }

    /// <summary>The grader marks the step as skipped, not passed.</summary>
    /// <exception cref="ConflictException">The part being flown has no such step, or it was already skipped in this try.</exception>
    public void Skip(string taskId, string stepId, double simTimeS)
    {
        var known = _part.Tasks.Any(t => t.Id == taskId && t.Steps.Any(s => s.Id == stepId));
        var already = SkipsOfThisTry.Any(s => s.TaskId == taskId && s.StepId == stepId);
        if (!known || already) throw new ConflictException("That step can't be skipped right now.");

        _skips.Add(new StepSkip(taskId, stepId, simTimeS));
        // A skip changes how the samples already taken in are read, so the try is followed again from its start.
        _run = new GradingRun(_part, TryStrictness, SkipsOfThisTry.ToList());
        foreach (var sample in _samples.Skip(_tryFirstSample)) _run.Add(sample);
    }

    /// <summary>The grade of the whole recording, each try at its own level.</summary>
    public GradeResult Grade() => RecordingGrader.Grade(_samples, _spec, _strictness, _skips, _tries);

    public LiveAttempt Live(double? nowSimS)
    {
        var start = Attempt.StartSimS;
        double? autoEndIn = _autoEnd && _lessonPassed && _doneAtS is { } doneAt ? Math.Max(0, AutoEndDelaySeconds - ((nowSimS ?? doneAt) - doneAt)) : null;
        var flown = Flown();
        var parts = _spec.Parts.Select(p =>
        {
            var own = flown.Where(t => t.PartId == p.Id).Select(t => t.Grade).ToList();
            var best = TryFlow.BestLevel(flown, p.Id);
            return new LivePart(p.Id, _tries.Count(t => t.PartId == p.Id) + _before.Count(t => t.PartId == p.Id), best >= _level, own.Count > 0 ? own.Max(g => g.Score) : null, best);
        }).ToList();
        return new LiveAttempt(
            Attempt.Id, Attempt.CourseId, Attempt.ExerciseId, (nowSimS ?? start) - start, _tries.Count(t => t.PartId == PartId), _doneAtS is not null, _autoEnd, autoEndIn,
            _latest, _latest is { } grade ? Guidance.Progress(_part, grade) : null, PartId, parts,
            _level, _repeat ? DrillScores() : null, _last, TryFlow.PassedLevel(PartIds, flown), Helped);
    }

    /// <summary>Scores of the finished tries at this drill in this recording, oldest first. Tries that don't count are left out.</summary>
    private List<double> DrillScores() =>
        _before.Concat(_earlier).Where(t => t.PartId == PartId).Select(t => Precision.Of(_spec.ForPart(t.PartId), t.Grade)).OfType<double>().ToList();

    private string Known(string partId) =>
        _spec.Parts.Any(p => p.Id == partId) ? partId : throw new ConflictException("This exercise has no such part.");
}
