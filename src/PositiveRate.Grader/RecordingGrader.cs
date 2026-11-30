using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>
/// Grades a whole recording, made of tries, each at one part of the exercise and one step of the mastery ladder.
/// A part is graded on its best try, and the recording passes when every part has. Pure, like the exercise grader.
/// </summary>
public static class RecordingGrader
{
    /// <summary>
    /// Whether a try is searched for the maneuver flown again after its graded steps, reported as ungraded hints.
    /// Off: only the student's press makes another try. The search is <see cref="ExerciseGrader.FindRepeats"/>.
    /// </summary>
    private static bool DetectRepeats => false;

    /// <param name="strictness">The student's profile. Each try is graded at its own level, whatever this one says.</param>
    /// <param name="tries">When each try began, of which part, and at which level. The first begins with the recording. Empty means one try at the first part, at the level of <paramref name="strictness"/>.</param>
    public static GradeResult Grade(IReadOnlyList<TelemetrySample> samples, ExerciseSpec spec, Strictness strictness, IReadOnlyList<StepSkip>? skips, IReadOnlyList<TryStart> tries)
    {
        var starts = tries.Count > 0 ? tries.OrderBy(t => t.T).ToList() : [new TryStart(double.MinValue, spec.Parts[0].Id, strictness.Level)];
        var graded = starts.Select((start, i) =>
        {
            var from = i == 0 ? double.MinValue : start.T;
            var to = i == starts.Count - 1 ? double.MaxValue : starts[i + 1].T;
            // A recording made before the exercise changed can name a part that is gone.
            var part = spec.Parts.FirstOrDefault(p => p.Id == start.PartId) ?? spec.Parts[0];
            var view = spec.ForPart(part.Id);
                        // A try begins at the sample its start names, which was the last one the try before it was read with.
            // So that sample belongs to the try before, or a step completed on it would be lost when the recording is graded again.
            var flown = samples.Where(s => s.SimTimeS > from && s.SimTimeS <= to).ToList();
            var began = flown.Count > 0 ? flown[0].SimTimeS : from;
            var ended = flown.Count > 0 ? flown[^1].SimTimeS : began;
            var level = strictness with { Level = start.Level };
            var ownSkips = skips?.Where(s => s.T >= from && s.T < to).ToList();
            var grade = ExerciseGrader.Grade(flown, view, level, ownSkips);
            return new TryResult(i + 1, began, ended, grade, DetectRepeats ? ExerciseGrader.FindRepeats(flown, view, level, ownSkips) : [], part.Id);
        }).ToList();

        return Combine(spec, graded);
    }

    /// <summary>
    /// The grade of an exercise from its tries, wherever they were flown: each part on its best try, and passed when every part is.
    /// A part's best try is a pass before a fail, then the higher level, then the higher score. The recording stands at the lowest level
    /// among its parts' best tries, so it is passed at level N when every part has a pass at N or above.
    /// A recording continued in a later sitting is graded this way from the tries of all its sittings.
    /// </summary>
    /// <param name="tries">At least one try, numbered from 1.</param>
    public static GradeResult Combine(ExerciseSpec spec, IReadOnlyList<TryResult> tries)
    {
        var best = spec.Parts.ToDictionary(p => p.Id, p => tries.Where(t => t.PartId == p.Id)
            .OrderByDescending(t => t.Grade.Passed).ThenByDescending(t => t.Grade.Level).ThenByDescending(t => t.Grade.Score).FirstOrDefault());
        var parts = spec.Parts.Select(p => new PartResult(p.Id, best[p.Id]?.Number, best[p.Id]?.Grade.Passed ?? false, best[p.Id]?.Grade.Score ?? 0, tries.Count(t => t.PartId == p.Id))).ToList();
        if (spec.Parts.Count == 1) return (best[spec.Parts[0].Id] ?? tries[0]).Grade with { Tries = tries, Parts = parts };

        var flownParts = best.Values.OfType<TryResult>().Select(t => t.Grade).ToList();
        if (flownParts.Count == 0) return tries[0].Grade with { Passed = false, Tries = tries, Parts = parts };

        var tasks = spec.Parts.SelectMany(p => p.Tasks.Select(id => best[p.Id]?.Grade.Tasks.FirstOrDefault(t => t.TaskId == id) ?? TaskResult.NotPerformed(id))).ToList();
        var integrity = new Integrity(
            flownParts.All(g => g.Integrity.Valid),
            flownParts.SelectMany(g => g.Integrity.Issues).Distinct().ToList(),
            flownParts.SelectMany(g => g.Integrity.Notes ?? []).Distinct().ToList());
        return flownParts[0] with
        {
            Passed = parts.All(p => p.Passed),
            Score = Rounding.ToTenth(flownParts.Average(g => g.Score)),
            Level = flownParts.Min(g => g.Level),
            Integrity = integrity,
            Tasks = tasks,
            Tries = tries,
            Parts = parts,
        };
    }
}
