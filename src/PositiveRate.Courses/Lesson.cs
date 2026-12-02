using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;
using PositiveRate.Grader;

namespace PositiveRate.Courses;

[JsonConverter(typeof(KebabEnumConverter<LessonKind>))]
public enum LessonKind
{
    /// <summary>Change one thing and watch what the aircraft does. Flown and graded.</summary>
    Effect,
    /// <summary>A procedure flown to a standard. Flown and graded.</summary>
    Maneuver,
    /// <summary>Walked through on the ground, and marked done by the student.</summary>
    Ground,
    /// <summary>Questions answered from memory.</summary>
    Drill,
    /// <summary>Material to read or watch somewhere else before the lessons that follow it. Nothing is flown, and the student marks it done.</summary>
    Study,
    /// <summary>The end of a stage: what the student can now do. Nothing is flown. The student marks it done to go on, or, where it has an exam, passes that or marks it done without it.</summary>
    Milestone,
}

/// <summary>Effects: change one thing, then watch what the aircraft does.</summary>
public sealed record Trial(string Change, string Watch, string? Tip = null);

/// <summary>Maneuvers and ground lessons: a procedure made of required steps.</summary>
public sealed record ProcedureSection(IReadOnlyList<string> Steps, string? Title = null, string? Intro = null);

public sealed record InstructorNote(string Text, string Source);

public sealed record DrillQuestion(string Q, string A);

public sealed record ReadMore(string Label, string Url);

/// <summary>Why the lesson matters, in plain language for a beginner, with further reading.</summary>
public sealed record LessonContext(string Text, IReadOnlyList<ReadMore> ReadMore);

/// <summary>The short theory read just before flying: what you do, how it feels from the seat, and the physics behind it.</summary>
public sealed record LessonInBrief(string Do, string Feel, string Why);

public sealed record StudyLink(string Label, string Url, string? Note = null);

/// <param name="Source">Whose material it is, such as "Navigraph Academy".</param>
/// <param name="LookFor">What to take from it, in our own words.</param>
/// <param name="Then">Ids of the lessons here that build on it. Each must come later in the course, so the material is always read first.</param>
/// <param name="LookForTitle">The heading over LookFor. Set where the material is optional and the list stands in for it.</param>
public sealed record LessonStudy(string Source, string Title, IReadOnlyList<StudyLink> Links, IReadOnlyList<string> LookFor, IReadOnlyList<string> Then, string? LookForTitle = null);

/// <summary>What finishing a stage means: what the student can now do, one thing per entry.</summary>
public sealed record LessonMilestone(IReadOnlyList<string> CanDo);

/// <summary>What a student reads about one lesson. A flown lesson also has an exercise with the same id, which says how it is graded.</summary>
public record Lesson
{
    public required string Id { get; init; }
    public required LessonKind Kind { get; init; }
    public required string Title { get; init; }
    public required string Tagline { get; init; }

    /// <summary>Why this lesson exists, in a paragraph.</summary>
    public required string Briefing { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string> Setup { get; init; } = [];
    public IReadOnlyList<Trial>? Trials { get; init; }
    public IReadOnlyList<ProcedureSection>? Sections { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string> Standards { get; init; } = [];

    /// <summary>Ids of the aircraft's figures that matter here, as the course's reference page lists them.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string> Targets { get; init; } = [];

    /// <summary>Ids of the theory topics to read with it.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string> Theory { get; init; } = [];
    public IReadOnlyList<InstructorNote>? InstructorNotes { get; init; }
    public IReadOnlyList<string>? CommonMistakes { get; init; }

    /// <summary>The id of a block of the course's reference page shown with the lesson, such as its drawing of the traffic pattern.</summary>
    public string? Diagram { get; init; }
    public IReadOnlyList<DrillQuestion>? Drill { get; init; }

    /// <summary>Set when the lesson isn't fully written. Nothing is invented to fill the gap.</summary>
    public string? Incomplete { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public LessonContext Context { get; init; } = new("", []);
    public LessonInBrief? InBrief { get; init; }

    /// <summary>Only a study lesson has it.</summary>
    public LessonStudy? Study { get; init; }

    /// <summary>Only the milestone lesson that ends a stage has it.</summary>
    public LessonMilestone? Milestone { get; init; }

    /// <summary>The id of the exam that must be passed to finish the lesson. Only a milestone can have one, and it is then done by the pass alone, never by hand.</summary>
    public string? Exam { get; init; }

    /// <summary>
    /// Flown alone, so its recorded time counts as solo time toward the course's requirements. Any other recorded time counts as
    /// flown with the instructor: the school is the instructor.
    /// </summary>
    public bool Solo { get; init; }

    [JsonIgnore]
    public bool IsFlown => Kind is LessonKind.Effect or LessonKind.Maneuver;
}

/// <summary>
/// A lesson with its place in the course, numbered within its stage as section.lesson.
/// A practice lesson is in no stage: its stage is 0, its section is its skill, and its code is "P" with the same numbering.
/// </summary>
public sealed record PlacedLesson : Lesson
{
    [SetsRequiredMembers]
    public PlacedLesson(Lesson lesson, int stage, string code, string section) : base(lesson)
    {
        Stage = stage;
        Code = code;
        Section = section;
    }

    public int Stage { get; }
    public string Code { get; }

    public string Section { get; }
}

/// <summary>A group of related lessons, normally two to five. Its theory is read first, then each lesson practises a part of it.</summary>
public sealed record CourseSection(string Id, string Title, string Summary, IReadOnlyList<string> Lessons, IReadOnlyList<string>? Theory = null)
{
    /// <summary>Ids of the theory topics read with the section.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<string> Theory { get; init; } = Theory ?? [];
}

public sealed record CourseStage(int Number, string Title, string Summary, IReadOnlyList<CourseSection> Sections);

/// <summary>
/// One skill of precision practice: lessons outside the course that train one thing, such as the feet.
/// They are never locked, belong to no stage, and are scored so the student can beat their own best.
/// </summary>
public sealed record PracticeSkill(string Id, string Title, string Summary, IReadOnlyList<string> Lessons);

/// <summary>Where a student can go once the course is done.</summary>
public sealed record CourseNext(string Title, string Text);

/// <summary>What the getting started page says about a course.</summary>
/// <param name="Goal">Where the course takes a newcomer, finishing the sentence "It takes you from never having touched the controls ...".</param>
/// <param name="Path">What the course covers and in which order, in a paragraph over the list of its stages.</param>
public sealed record CourseWelcome(string? Goal = null, string? Path = null, IReadOnlyList<CourseNext>? After = null);

/// <summary>
/// One thing a course asks for beside its lessons: so many hours, or so many landings, logged in the course.
/// Counts says which recorded time is counted: "all", "solo" (lessons marked solo), or "dual" (all the others).
/// </summary>
/// <param name="Hours">Hours of recorded time. Either this or Landings.</param>
/// <param name="Landings">Either this or Hours.</param>
/// <param name="Source">Where the figure comes from, such as a regulation.</param>
public sealed record CourseRequirement(string Id, string Label, double? Hours = null, int? Landings = null, string Counts = "all", string? Source = null, string? Note = null);

/// <param name="Requirements">Logged time and landings the course asks for, beside its lessons, before it counts as complete.</param>
/// <param name="Intro">What the course is, in a paragraph, at the head of its flight plan.</param>
/// <param name="Later">What the course doesn't cover yet, said under its stages.</param>
/// <param name="Links">Where to read more about the whole course.</param>
public sealed record Course(IReadOnlyList<CourseStage> Stages, IReadOnlyList<PracticeSkill>? Practice = null, string? Intro = null, string? Later = null, IReadOnlyList<CourseLink>? Links = null, IReadOnlyList<CourseRequirement>? Requirements = null, CourseWelcome? Welcome = null)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<PracticeSkill> Practice { get; init; } = Practice ?? [];
}
