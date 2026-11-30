namespace PositiveRate.Grader;

/// <summary>Checks what the JSON reader can't: that the parts of an exercise refer to each other correctly.</summary>
public static class SpecValidator
{
    /// <summary>
    /// The longest any time in an exercise may be, in seconds: an hour. A hold or a watching time is seconds or minutes;
    /// far beyond that the step can't be flown.
    /// </summary>
    public const double LongestSeconds = 3600;

    public static IReadOnlyList<string> Problems(ExerciseSpec spec)
    {
        var problems = new List<string>();
        if (spec.Tasks.Count == 0) problems.Add("It has no tasks.");
        if (Duplicate(spec.Tasks.Select(t => t.Id)) is { } task) problems.Add($"Task id '{task}' is used twice.");

        if (Duplicate(spec.Parts.Select(p => p.Id)) is { } part) problems.Add($"Part id '{part}' is used twice.");
        foreach (var p in spec.Parts)
        {
            var own = spec.Tasks.Where(t => p.Tasks.Contains(t.Id)).ToList();
            if (own.Count == 0) problems.Add($"Part '{p.Id}' has no tasks.");
            if (spec.Parts.Count > 1 && p.Title.Length == 0) problems.Add($"Part '{p.Id}' needs a title.");
            if (p.Caution is not null && string.IsNullOrWhiteSpace(p.Caution)) problems.Add($"Part '{p.Id}' has a caution that says nothing.");
        }

        if (spec.StartPlace is { } place)
        {
            if (string.IsNullOrWhiteSpace(place.Name)) problems.Add("Its start place needs a name the student is shown.");
            if (place.LatitudeDeg is not (>= -90 and <= 90) || place.LongitudeDeg is not (>= -180 and <= 180) || place.HeadingDegTrue is not (>= 0 and <= 360))
                problems.Add("Its start place needs a latitude from -90 to 90, a longitude from -180 to 180, and a true heading from 0 to 360.");
        }

        var charted = spec.Focus.Select(f => f.Field.Name).ToHashSet();
        foreach (var t in spec.Tasks) problems.AddRange((t.Charts ?? []).Where(f => !charted.Contains(f)).Select(f => $"Task '{t.Id}' charts '{f}', which the exercise doesn't list under focus."));
        foreach (var t in spec.Tasks) problems.AddRange(TaskProblems(t).Select(p => $"Task '{t.Id}': {p}"));
        return problems;
    }

    private static IEnumerable<string> TaskProblems(TaskSpec task)
    {
        var steps = task.Steps.Select(s => s.Id).ToHashSet();
        var checks = task.Checks.Select(c => c.Id).ToHashSet();

        if (Duplicate(task.Steps.Select(s => s.Id)) is { } step) yield return $"step id '{step}' is used twice.";
        // Prompts wait for "start" or for a step by its id, and announcements are named "ann:" plus the step id.
        foreach (var reserved in task.Steps.Where(s => s.Id == "start" || s.Id.StartsWith("ann:", StringComparison.Ordinal)))
            yield return $"step id '{reserved.Id}' is reserved.";
        foreach (var waiting in task.Steps.Where(s => s.Confirm && !s.Manual))
            yield return $"step '{waiting.Id}' waits for the student's word, so it must be a manual step.";
        if (checks.Overlaps(steps)) yield return "a check and a step share an id, and they are reported in one list.";
        if (Duplicate(task.Checks.Select(c => c.Id)) is { } check) yield return $"check id '{check}' is used twice.";
        if (task.Guide.Count == 0) yield return "it has no prompts.";

        foreach (var failure in task.Failures)
        {
            if (!steps.Contains(failure.Step)) yield return $"a failure names the unknown step '{failure.Step}'.";
            if (failure.Systems.Count == 0) yield return "a failure names no system.";
            if (failure.AfterSeconds < 0 || failure.UpToSeconds < failure.AfterSeconds) yield return "a failure's 'upToSeconds' must not be before its 'afterSeconds', and neither below zero.";
        }

        foreach (var notice in task.Notice.Where(n => !checks.Contains(n.Check)))
            yield return $"observation '{notice.Id}' names the unknown check '{notice.Check}'.";

        foreach (var c in task.Checks)
        {
            foreach (var id in c.StepsReferenced.Where(id => !steps.Contains(id)))
                yield return $"check '{c.Id}' names the unknown step '{id}'.";
            if (RelaxedProblem(c) is { } relaxed) yield return relaxed;
            // A limit of zero or less can't be scored against, and an ideal at or past the limit leaves nothing between the two.
            var (limit, ideal) = c switch
            {
                LimitCheck l => (l.Limit, l.Ideal),
                TrackCheck t => (t.Limit, t.Ideal),
                MaxDurationCheck d => (d.Limit, d.Ideal),
                _ => (1.0, 0.0),
            };
            if (ideal < 0 || ideal >= limit) yield return $"check '{c.Id}' needs an ideal from zero to below its limit.";
            // What must be reached is scored by how far it was reached: at zero or below, the score leaves 0 to 100.
            if (c is DurationCheck { Limit: <= 0 } lasted) yield return $"check '{c.Id}' has a limit of {Number(lasted.Limit)}: it must be above zero.";
            if (c is ChangeCheck { Target: <= 0 } change) yield return $"check '{c.Id}' has a target of {Number(change.Target)}: it must be above zero.";
            if (c is OpposesCheck { Min: < 1 } opposes) yield return $"check '{c.Id}' asks for {Number(opposes.Min)} movements (min): it must be at least 1.";
            if (c is OvershootCheck { Beyond: not (1 or -1) }) yield return $"check '{c.Id}' goes beyond 1 (above) or -1 (below).";
        }

        foreach (var s in task.Steps)
        {
            if (NotATime(s.HoldSeconds) || NotATime(s.MinSeconds ?? 0) || NotATime(s.Grace?.Seconds ?? 0))
                yield return $"step '{s.Id}' has a time of {Odd(s.HoldSeconds, s.MinSeconds ?? 0, s.Grace?.Seconds ?? 0)} seconds. {TimeRule}";
            foreach (var id in s.Conditions.Concat(s.Announce).Concat(s.Until).Concat(s.Aims).Concat(s.Grace?.Within ?? []).Concat(task.Throughout).SelectMany(c => c.StepsReferenced).Where(id => !steps.Contains(id)))
                yield return $"step '{s.Id}' names the unknown step '{id}'.";
        }

        var milestones = steps.Concat(task.Steps.Where(s => s.Announce.Count > 0).Select(s => "ann:" + s.Id)).Append("start").ToHashSet();
        foreach (var prompt in task.Guide.Where(g => !milestones.Contains(g.After)))
            yield return $"a prompt waits for the unknown milestone '{prompt.After}'.";
    }

    private static readonly string TimeRule = $"A time is from 0 to {Number(LongestSeconds)} seconds.";

    private static bool NotATime(double seconds) => seconds is not (>= 0 and <= LongestSeconds);

    /// <summary>The first of the times that isn't one, as it is written in a message.</summary>
    private static string Odd(params double[] seconds) => Number(seconds.First(NotATime));

    private static string Number(double value) => value.ToString("G10", System.Globalization.CultureInfo.InvariantCulture);

    private static string? Duplicate(IEnumerable<string> ids) => ids.GroupBy(id => id).FirstOrDefault(g => g.Count() > 1)?.Key;

    private static string? RelaxedProblem(CheckSpec check)
    {
        if (check.Relaxed is null) return null;
        if (check.Relaxed.Count == 0) return $"check '{check.Id}' has relaxed limits that change nothing.";
        if (check.Info) return $"check '{check.Id}' only records, so it has no limit to relax.";
        try
        {
            check.Widened();
            return null;
        }
        catch (InvalidDataException e)
        {
            return e.Message;
        }
    }
}
