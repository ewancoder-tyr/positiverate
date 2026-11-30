using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>Grades one try from its samples.</summary>
public static class ExerciseGrader
{
    /// <summary>Raised whenever a change to the grader can change a grade. Each grade records it.</summary>
    public const string Version = "18";

    private const double MinRepeatSeconds = 10;

    public static GradeResult Grade(IReadOnlyList<TelemetrySample> samples, ExerciseSpec spec, Strictness strictness, IReadOnlyList<StepSkip>? skips = null) =>
        Run(samples, spec, strictness, skips).Result();

    private static GradingRun Run(IReadOnlyList<TelemetrySample> samples, ExerciseSpec spec, Strictness strictness, IReadOnlyList<StepSkip>? skips)
    {
        var run = new GradingRun(spec, strictness, skips);
        foreach (var sample in samples) run.Add(sample);
        return run;
    }

    /// <summary>Further complete runs of the whole exercise after the first one. Only a hint: detection can be wrong.</summary>
    public static IReadOnlyList<DetectedRepeat> FindRepeats(IReadOnlyList<TelemetrySample> samples, ExerciseSpec spec, Strictness strictness, IReadOnlyList<StepSkip>? skips = null)
    {
        return SequenceRepeats(Run(samples, spec, strictness, skips).Samples, spec, strictness, skips);
    }

    private static List<DetectedRepeat> SequenceRepeats(List<TelemetrySample> samples, ExerciseSpec spec, Strictness strictness, IReadOnlyList<StepSkip>? skips)
    {
        var repeats = new List<DetectedRepeat>();
        // A run of nothing but hand-marked steps would "complete" on its own, again and again.
        if (spec.Tasks.All(t => t.Steps.All(s => s.Manual))) return repeats;

        var cursor = 0;
        for (var round = 0; ; round++)
        {
            var results = new List<TaskResult>();
            var start = cursor;
            SequenceRun? previous = null;
            for (var i = 0; i < spec.Tasks.Count; i++)
            {
                var task = spec.Tasks[i];
                // A skip belongs to the run it was pressed in. Left in place it would skip the step in every later run.
                var sequence = new SequenceRun(task, cursor, round == 0 ? skips : null, GradingRun.AfterOpening(spec, i), pauseSeconds: GradingRun.PauseAfter(spec, i, previous));
                sequence.Advance(samples);
                previous = sequence;
                var result = sequence.Result(samples, strictness);
                if (result.Status != TaskProgress.Complete) return repeats;

                results.Add(result);
                cursor = sequence.End;
            }

            if (cursor <= start) return repeats;

            var repeat = ToRepeat(results);
            if (round > 0 && repeat.EndS - repeat.StartS >= MinRepeatSeconds) repeats.Add(repeat);
        }
    }

    private static DetectedRepeat ToRepeat(IReadOnlyList<TaskResult> tasks) =>
        new(tasks.Min(t => t.StartS!.Value), tasks.Max(t => t.EndS!.Value), tasks.All(t => t.Passed), Rounding.ToTenth(tasks.Average(t => t.Score)));
}
