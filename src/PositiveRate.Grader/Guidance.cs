namespace PositiveRate.Grader;

/// <summary>Where the student is in one task's list of prompts: the index of the prompt now in force, or -1 before the first.</summary>
public sealed record TaskGuide(string TaskId, int Current, bool Complete);

/// <summary>
/// The instructor's voice for one try: decides, from the grade so far, which prompts are due, and gives each one once.
/// Deterministic, like the grader, so any client (the web page, a cockpit plugin) gets the same instruction.
/// </summary>
public sealed class Guidance(ExerciseSpec spec)
{
    private const string AtStart = "start";

    private readonly HashSet<(string TaskId, int Prompt)> _given = [];

    /// <summary>The prompts that became due with this grade, in the order to speak them.</summary>
    public IReadOnlyList<string> NewPrompts(GradeResult grade)
    {
        TaskResult ResultOf(TaskSpec t) => grade.Tasks.First(r => r.TaskId == t.Id);

        var task = spec.Tasks.FirstOrDefault(t => ResultOf(t).Status != TaskProgress.Complete);
        if (task is null) return [];

        var result = ResultOf(task);
        // Holding what the opening task established: nothing is called until the pause is over.
        if (result.StartsInS is not null) return [];

        var due = new List<string>();
        for (var i = 0; i < task.Guide.Count; i++)
        {
            var prompt = task.Guide[i];
            if ((prompt.After == AtStart || result.Milestones.Contains(prompt.After)) && _given.Add((task.Id, i))) due.Add(prompt.Say);
        }

        return due;
    }

    public static IReadOnlyList<TaskGuide> Progress(ExerciseSpec spec, GradeResult grade) => spec.Tasks.Select(task =>
    {
        var result = grade.Tasks.First(r => r.TaskId == task.Id);
        if (result.Status == TaskProgress.Complete) return new TaskGuide(task.Id, task.Guide.Count, true);

        // A task waits its turn behind the tasks before it: none of its prompts is in force yet.
        var waiting = spec.Tasks.TakeWhile(t => t != task).Any(t => grade.Tasks.First(r => r.TaskId == t.Id).Status != TaskProgress.Complete);
        if (waiting || result.StartsInS is not null) return new TaskGuide(task.Id, -1, false);

        var current = -1;
        for (var i = 0; i < task.Guide.Count; i++)
        {
            var after = task.Guide[i].After;
            if (after == AtStart || result.Milestones.Contains(after)) current = i;
        }

        return new TaskGuide(task.Id, current, false);
    }).ToList();
}
