using PositiveRate.Grader;

namespace PositiveRate.Courses;

/// <summary>
/// Lessons put in their places. The course file decides the order and the numbering.
/// Every lesson belongs to exactly one section of the course, or to one practice skill.
/// </summary>
public sealed class Curriculum
{
    /// <exception cref="InvalidDataException">The course, lessons, and exercises don't fit together. The message lists every problem.</exception>
    /// <param name="exams">The ids of the exams that exist.</param>
    public Curriculum(Course course, IReadOnlyCollection<Lesson> lessons, IReadOnlyCollection<ExerciseSpec> exercises, IReadOnlyCollection<string>? exams = null)
    {
        Course = course;
        var byId = CourseIds.ById(lessons, l => l.Id, "lesson");
        var problems = new List<string>();

        Lessons = course.Stages.SelectMany(stage => stage.Sections.SelectMany((section, s) => section.Lessons.Select((id, l) =>
            byId.TryGetValue(id, out var lesson) ? new PlacedLesson(lesson, stage.Number, $"{s + 1}.{l + 1}", section.Id) : Missing(id, section.Id, problems))))
            .OfType<PlacedLesson>().ToList();
        Practice = course.Practice.SelectMany((skill, s) => skill.Lessons.Select((id, l) =>
            byId.TryGetValue(id, out var lesson) ? new PlacedLesson(lesson, 0, $"P{s + 1}.{l + 1}", skill.Id) : Missing(id, skill.Id, problems)))
            .OfType<PlacedLesson>().ToList();

        _lessonOf = exercises.GroupBy(e => e.ExerciseId).ToDictionary(g => g.Key, g => g.First().LessonId);
        problems.AddRange(Problems(course, lessons, exercises));
        problems.AddRange(AlternativeProblems(exercises));
        problems.AddRange(ExamProblems(lessons, exams ?? []));
        if (problems.Count > 0) throw new InvalidDataException("The syllabus doesn't fit together. " + string.Join(" ", problems));
    }

    public Course Course { get; }

    /// <summary>In course order, without the practice lessons.</summary>
    public IReadOnlyList<PlacedLesson> Lessons { get; }

    /// <summary>Stand beside the course: never locked, and not counted in its progress.</summary>
    public IReadOnlyList<PlacedLesson> Practice { get; }

    private readonly Dictionary<string, string> _lessonOf;

    public bool Has(string lessonId) => Lessons.Concat(Practice).Any(l => l.Id == lessonId);

    /// <summary>The lesson an exercise passes: its own id, or the lesson it is another way to fly. An unknown id is taken as it is.</summary>
    public string LessonOf(string exerciseId) => _lessonOf.GetValueOrDefault(exerciseId, exerciseId);

    /// <summary>The lesson an exercise belongs to is flown alone, so its time counts as solo.</summary>
    public bool IsSolo(string exerciseId) => Lessons.Concat(Practice).Any(l => l.Id == LessonOf(exerciseId) && l.Solo);

    /// <summary>The title of the lesson an exercise belongs to. Null when there is no such lesson.</summary>
    public string? Title(string exerciseId) => Lessons.Concat(Practice).FirstOrDefault(l => l.Id == LessonOf(exerciseId))?.Title;

    /// <summary>Another way to fly a lesson stands beside the lesson's own exercise, and the student tells them apart by their variants.</summary>
    private IEnumerable<string> AlternativeProblems(IReadOnlyCollection<ExerciseSpec> exercises)
    {
        var own = exercises.Where(e => e.AlternativeOf is null).Select(e => e.ExerciseId).ToHashSet();
        var flown = Lessons.Where(l => l.IsFlown).Select(l => l.Id).ToHashSet();
        foreach (var e in exercises.Where(e => e.AlternativeOf is { } lesson && (lesson == e.ExerciseId || !own.Contains(lesson) || !flown.Contains(lesson))))
            yield return $"Exercise '{e.ExerciseId}' is another way to fly '{e.AlternativeOf}', which isn't a flown lesson of the course with an exercise of its own.";
        foreach (var lesson in exercises.GroupBy(e => e.LessonId))
        {
            var ways = lesson.ToList();
            if (ways.Count == 1)
            {
                if (ways[0].Variant is not null) yield return $"Exercise '{ways[0].ExerciseId}' names a variant, but its lesson has no other exercise to choose from.";
                continue;
            }
            if (ways.Any(e => string.IsNullOrWhiteSpace(e.Variant))) yield return $"Lesson '{lesson.Key}' has several exercises, and each must name its variant.";
            foreach (var variant in Repeated(ways.Select(e => e.Variant).OfType<string>())) yield return $"Lesson '{lesson.Key}' has the variant '{variant}' twice.";
            if (Practice.Any(l => l.Id == lesson.Key)) yield return $"Practice lesson '{lesson.Key}' has several exercises: a drill is one movement.";
        }
    }

    private static PlacedLesson? Missing(string id, string group, List<string> problems)
    {
        problems.Add($"Section '{group}' names the lesson '{id}', which doesn't exist.");
        return null;
    }

    private IEnumerable<string> Problems(Course course, IReadOnlyCollection<Lesson> lessons, IReadOnlyCollection<ExerciseSpec> exercises)
    {
        var sections = course.Stages.SelectMany(s => s.Sections).ToList();
        foreach (var id in Repeated(sections.Select(s => s.Id).Concat(course.Practice.Select(s => s.Id)))) yield return $"Section id '{id}' is used twice.";
        foreach (var id in Repeated(sections.SelectMany(s => s.Lessons).Concat(course.Practice.SelectMany(s => s.Lessons)))) yield return $"Lesson '{id}' is placed twice.";
        // Practice is scored from recordings, so there is nothing in it to read or tick off.
        var flown = lessons.Where(l => l.IsFlown).Select(l => l.Id).ToHashSet();
        foreach (var skill in course.Practice)
        {
            if (skill.Lessons.Count == 0) yield return $"Practice skill '{skill.Id}' has no lessons.";
            foreach (var id in skill.Lessons.Where(id => !flown.Contains(id) && lessons.Any(l => l.Id == id))) yield return $"Practice lesson '{id}' isn't flown, so it can't be scored.";
        }
        foreach (var section in sections.Where(s => s.Lessons.Count == 0)) yield return $"Section '{section.Id}' has no lessons.";

        foreach (var requirement in course.Requirements ?? [])
        {
            if (requirement.Hours is > 0 == requirement.Landings is > 0) yield return $"The requirement '{requirement.Id}' must ask for hours or for landings, one of the two.";
            if (requirement.Counts is not ("all" or "solo" or "dual")) yield return $"The requirement '{requirement.Id}' counts '{requirement.Counts}': it must be all, solo, or dual.";
        }
        foreach (var id in Repeated((course.Requirements ?? []).Select(r => r.Id))) yield return $"The requirement '{id}' is there twice.";
        foreach (var lesson in lessons.Where(l => l.Solo && !l.IsFlown)) yield return $"Lesson '{lesson.Id}' is marked solo but isn't flown.";

        foreach (var number in course.Stages.GroupBy(s => s.Number).Where(g => g.Count() > 1).Select(g => g.Key)) yield return $"Stage number {number} is used twice.";
        // A stage needs no milestone. One that has it ends on it, and only there, so finishing a stage is never passed over.
        var kinds = lessons.GroupBy(l => l.Id).ToDictionary(g => g.Key, g => g.First().Kind);
        foreach (var stage in course.Stages)
        {
            var ids = stage.Sections.SelectMany(s => s.Lessons).Where(kinds.ContainsKey).ToList();
            var milestones = ids.Count(id => kinds[id] == LessonKind.Milestone);
            if (milestones > 1 || (milestones == 1 && kinds[ids[^1]] != LessonKind.Milestone))
                yield return $"Stage {stage.Number} has a milestone lesson that isn't its one last lesson.";
        }
        var placed = sections.SelectMany(s => s.Lessons).Concat(course.Practice.SelectMany(s => s.Lessons)).ToHashSet();
        foreach (var lesson in lessons.Where(l => !placed.Contains(l.Id))) yield return $"Lesson '{lesson.Id}' is in no section of the course and in no practice skill.";

        // A flown lesson is graded, so it needs an exercise. A lesson read or walked through on the ground must not have one.
        var graded = exercises.Where(e => e.AlternativeOf is null).Select(e => e.ExerciseId).ToHashSet();
        foreach (var lesson in lessons.Where(l => l.IsFlown != graded.Contains(l.Id)))
            yield return lesson.IsFlown ? $"Lesson '{lesson.Id}' is flown but has no exercise." : $"Lesson '{lesson.Id}' isn't flown but has an exercise.";
        foreach (var id in graded.Except(lessons.Select(l => l.Id))) yield return $"Exercise '{id}' has no lesson.";

        // What a study lesson prepares for must come after it, so the material is always read before it is flown.
        var order = Lessons.Select((l, i) => (l.Id, i)).GroupBy(x => x.Id).ToDictionary(g => g.Key, g => g.First().i);
        foreach (var lesson in lessons.Where(l => l.Study is not null && order.ContainsKey(l.Id)))
            foreach (var id in lesson.Study!.Then)
            {
                if (!order.TryGetValue(id, out var at)) yield return $"Study lesson '{lesson.Id}' prepares for '{id}', which isn't in the course.";
                else if (at < order[lesson.Id]) yield return $"Study lesson '{lesson.Id}' prepares for '{id}', which comes before it.";
            }

        foreach (var lesson in lessons)
        {
            if (lesson.Kind == LessonKind.Effect && lesson.Trials is not { Count: > 0 }) yield return $"Lesson '{lesson.Id}' shows an effect but has nothing to try.";
            if (lesson.Kind is LessonKind.Ground or LessonKind.Maneuver && lesson.Sections is not { Count: > 0 }) yield return $"Lesson '{lesson.Id}' has no procedure.";
            if (lesson.Kind == LessonKind.Drill && lesson.Drill is not { Count: > 0 }) yield return $"Lesson '{lesson.Id}' is a knowledge check with no questions.";
            if (lesson.Kind == LessonKind.Study && lesson.Study is not { Links.Count: > 0, LookFor.Count: > 0 }) yield return $"Lesson '{lesson.Id}' is a study lesson with nothing to open or nothing to look for.";
            if (lesson.Kind != LessonKind.Study && lesson.Study is not null) yield return $"Lesson '{lesson.Id}' sends the student elsewhere but isn't a study lesson.";
            if (lesson.Kind == LessonKind.Milestone && lesson.Milestone is not { CanDo.Count: > 0 }) yield return $"Lesson '{lesson.Id}' is a milestone that doesn't say what the student can now do.";
            if (lesson.Kind != LessonKind.Milestone && lesson.Milestone is not null) yield return $"Lesson '{lesson.Id}' lists what the student can now do but isn't a milestone.";
        }
    }

    /// <summary>An exam closes a stage: it belongs to one milestone, and every exam must belong to one, or nobody could ever sit it.</summary>
    private static IEnumerable<string> ExamProblems(IReadOnlyCollection<Lesson> lessons, IReadOnlyCollection<string> exams)
    {
        var examined = lessons.Where(l => l.Exam is not null).ToList();
        foreach (var lesson in examined.Where(l => l.Kind != LessonKind.Milestone)) yield return $"Lesson '{lesson.Id}' has an exam but isn't a milestone.";
        foreach (var lesson in examined.Where(l => !exams.Contains(l.Exam!))) yield return $"Lesson '{lesson.Id}' names the exam '{lesson.Exam}', which doesn't exist.";
        foreach (var id in Repeated(examined.Select(l => l.Exam!))) yield return $"Exam '{id}' is used by two lessons.";
        foreach (var id in exams.Except(examined.Select(l => l.Exam!))) yield return $"Exam '{id}' belongs to no lesson.";
    }

    private static IEnumerable<string> Repeated(IEnumerable<string> ids) => ids.GroupBy(id => id).Where(g => g.Count() > 1).Select(g => g.Key);
}
