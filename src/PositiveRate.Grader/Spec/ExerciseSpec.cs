using System.Text.Json.Serialization;
using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>One exercise as data: what to fly, how it is recognized in telemetry, and what is checked.</summary>
public sealed record ExerciseSpec
{
    public required string ExerciseId { get; init; }

    /// <summary>Raised whenever the exercise changes in a way that changes grades. Each grade records it.</summary>
    public required int SyllabusVersion { get; init; }

    /// <summary>
    /// The aircraft this exercise is written for, as its ICAO type designator: "C172".
    /// Its speeds and power settings are that aircraft's, so another aircraft needs its own exercises.
    /// </summary>
    public required string Aircraft { get; init; }

    /// <summary>The fields charted in the debrief.</summary>
    public required IReadOnlyList<FocusField> Focus { get; init; }

    public SetUpSpec? SetUp { get; init; }

    /// <summary>
    /// The weather the exercise is written for. Left out, a clear sky, calm wind, and smooth air.
    /// Written as null, the exercise is flown in the weather of the day, and the school offers to set none: a cross-country planned from a real briefing.
    /// </summary>
    public WeatherSpec? Weather { get; init; } = new();

    /// <summary>
    /// A particular spot the student may choose to begin at, cold and dark, in a new flight of the sim. Left out, as nearly always: the exercise
    /// is flown where the aircraft is.
    /// </summary>
    public StartPlaceSpec? StartPlace { get; init; }

    /// <summary>
    /// The lesson this exercise is another way to fly, such as on a different panel of the same aircraft. Left out, the exercise is the one
    /// of the lesson with its own id. A pass of any of a lesson's exercises passes the lesson.
    /// </summary>
    public string? AlternativeOf { get; init; }

    /// <summary>What the student chooses this exercise by among the lesson's exercises, such as "G1000". Given on each of them when there are several.</summary>
    public string? Variant { get; init; }

    /// <summary>The lesson this exercise passes.</summary>
    [JsonIgnore]
    public string LessonId => AlternativeOf ?? ExerciseId;

    /// <summary>The exercise fails systems of the aircraft while it is flown, so it is only recorded once the student has agreed to that.</summary>
    [JsonIgnore]
    public bool FailsSystems => Tasks.Any(t => t.Failures.Count > 0);

    /// <summary>
    /// The shared opening task this exercise starts from, by its name in the syllabus's entries file: "level" is established straight-and-level flight.
    /// The reader puts that task first in Tasks, so it is flown the same way in every exercise that names it.
    /// An exercise that lists its parts names the entry on each part instead.
    /// </summary>
    public string? Entry { get; init; }

    public required IReadOnlyList<TaskSpec> Tasks { get; init; }

    /// <summary>
    /// The parts the exercise is flown in, one at a time: the student flies one, sees its grade, and repeats it or moves on.
    /// Left out of the file, the whole exercise is one part. After reading there is always at least one.
    /// </summary>
    public IReadOnlyList<PartSpec> Parts { get; init; } = [];

    /// <summary>The part's own place, or the exercise's.</summary>
    public SetUpSpec? SetUpFor(string? partId) => Parts.FirstOrDefault(p => p.Id == partId)?.SetUp ?? SetUp;

    /// <summary>The weather a part is written for: the part's own, or the exercise's. Null where the exercise is flown in the weather of the day.</summary>
    public WeatherSpec? WeatherFor(string? partId) => Weather is null ? null : Parts.FirstOrDefault(p => p.Id == partId)?.Weather ?? Weather;

    /// <summary>The exercise as the grader sees it while one part is flown: only that part's tasks.</summary>
    public ExerciseSpec ForPart(string partId)
    {
        var part = Parts.FirstOrDefault(p => p.Id == partId) ?? Parts[0];
        return Parts.Count == 1 ? this : this with { Tasks = Tasks.Where(t => part.Tasks.Contains(t.Id)).ToList(), Parts = [part] };
    }

    /// <summary>
    /// The exercise has no mastery ladder: it is passed or not, with no levels above. For one with nothing to fly more exactly,
    /// such as finding the controls in the cockpit, where tighter limits would mean nothing.
    /// </summary>
    public bool NoLadder { get; init; }

    /// <summary>
    /// The exercise is flown without help unless the student turns it on in flight: the instructor names no missed target, and the in-flight
    /// view shows only what the instructor called, with no targets, readings, or hold. Grading is the same. For a check ride, such as the first solo.
    /// </summary>
    public bool Unaided { get; init; }

    /// <summary>Being on the ground voids an airborne exercise. Set for exercises that include the ground.</summary>
    public bool AllowGround { get; init; }
}

public sealed record FocusField(TelemetryField Field, string Label, string Unit);

/// <summary>
/// Where the connector may place the aircraft before the exercise. Place is "final", "base" (a left base leg, DistanceNm out from the threshold),
/// or "runway" at the closest airport, left out for in the air,
/// or "parked": the aircraft stays where it stands and only a stopped engine is started. The weather is never part of it: see <see cref="WeatherSpec"/>.
/// AimPointM is where the 3° path the aircraft is placed on (on final or base) meets the runway, in meters past the threshold: left out, the usual
/// aiming point about 1,000 ft in; a short-field landing names its own, so the student is handed the path to the point to land on.
/// </summary>
public sealed record SetUpSpec(double HeightAglFt, double AirspeedKt, double PitchDeg, double ElevatorTrim, double FlapRatio, string? Place = null, double? DistanceNm = null, double? AimPointM = null);

/// <summary>
/// One part of an exercise: tasks flown in a row and graded together. Entry names the shared opening task it starts from,
/// which the reader puts first in its tasks.
/// </summary>
public sealed record PartSpec
{
    public const string Whole = "main";

    public required string Id { get; init; }
    public required string Title { get; init; }
    public string? Entry { get; init; }

    /// <summary>The ids of its tasks, in the order they are flown.</summary>
    public required IReadOnlyList<string> Tasks { get; init; }

    /// <summary>The part's short theory, read just before flying it.</summary>
    public PartBrief? Brief { get; init; }

    /// <summary>
    /// A safety caution the student must have read before flying the part, in a sentence or two: what holds in a real aircraft where the part
    /// does otherwise. The lesson's start screen shows it while the part is chosen. Not for theory, which is the brief's.
    /// </summary>
    public string? Caution { get; init; }

    /// <summary>Where the aircraft is placed for this part, when that differs from the exercise's: a takeoff and a landing in one lesson.</summary>
    public SetUpSpec? SetUp { get; init; }

    /// <summary>The weather this part is written for, when that differs from the exercise's: the same landing in a stronger wind.</summary>
    public WeatherSpec? Weather { get; init; }
}

/// <summary>What the student does in a part, how it feels from the seat, and the physics behind it.</summary>
public sealed record PartBrief(string Do, string Feel, string Why);

/// <summary>Something the student should notice, compared in the debrief with the check that shows whether it happened.</summary>
public sealed record NoticeSpec(string Id, string Text, string Check);

/// <summary>A spoken prompt, given once the milestone named in After is reached. Phase groups prompts in the display, and Goals are shown under the prompt, one thing to achieve or to notice per line.</summary>
public sealed record GuideStep(string After, string Say, string? Phase = null, IReadOnlyList<string>? Goals = null);

public sealed record TaskSpec
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required IReadOnlyList<string> How { get; init; }
    public required IReadOnlyList<NoticeSpec> Notice { get; init; }
    public required IReadOnlyList<GuideStep> Guide { get; init; }
    public required TaskPattern Pattern { get; init; }
    public required IReadOnlyList<CheckSpec> Checks { get; init; }

    /// <summary>
    /// Limits that are graded over the whole task, shown beside every step so the student sees them: a load factor, an airspeed range.
    /// They never hold a step up. Change conditions measure from where the task's checks do: its start, or the end of its first step.
    /// </summary>
    public IReadOnlyList<ConditionSpec> Throughout { get; init; } = [];

    /// <summary>
    /// The fields charted for this task in the debrief, from the exercise's Focus. Left out, all of them:
    /// an exercise in parts charts many fields, and each task only needs its own.
    /// </summary>
    public IReadOnlyList<string>? Charts { get; init; }

    /// <summary>Systems that fail while the task is flown. Only in a task flown step by step.</summary>
    public IReadOnlyList<FailureSpec> Failures { get; init; } = [];

    /// <summary>
    /// A shared opening task, put in by the reader: it sets up the flight the next task starts from.
    /// It must be completed, and it doesn't count toward the score.
    /// </summary>
    public bool Opening { get; init; }

    /// <summary>The ordered steps, for a task flown as a sequence. Empty otherwise.</summary>
    [JsonIgnore]
    public IReadOnlyList<StepSpec> Steps => (Pattern as SequencePattern)?.Steps ?? [];
}

/// <summary>
/// One required step of a sequence. With Announce conditions it isn't called for until they are met, so a prompt like
/// "abeam the touchdown point" is spoken at that point. It is done when all Conditions have held for HoldSeconds, and Until, if given, is met.
/// A manual step can't be measured: it moves on after HoldSeconds and is confirmed in the debrief.
/// MinSeconds keeps the prompt up at least that long, so an observation isn't rushed when its condition is met at once.
/// Measure marks the held stretch as what the task's checks look at.
/// </summary>
public sealed record StepSpec
{
    public required string Id { get; init; }
    public required string Text { get; init; }
    public required IReadOnlyList<ConditionSpec> Conditions { get; init; }
    public required double HoldSeconds { get; init; }
    public bool Manual { get; init; }

    /// <summary>
    /// A manual step that waits for the student to say it is done, however long that takes, in place of moving on after HoldSeconds.
    /// For something to look at or set up without hurry, where a press is no burden: on the ground.
    /// </summary>
    public bool Confirm { get; init; }
    public bool Measure { get; init; }
    public IReadOnlyList<ConditionSpec> Announce { get; init; } = [];
    public IReadOnlyList<ConditionSpec> Until { get; init; } = [];

    /// <summary>
    /// Targets that are graded at or over this step and shown with it, but never hold it up: the touchdown point of a landing.
    /// Use them where waiting for the target would strand the student. Everything else graded belongs in Conditions.
    /// </summary>
    public IReadOnlyList<ConditionSpec> Aims { get; init; } = [];
    public double? MinSeconds { get; init; }

    /// <summary>Short lapses that don't start the hold again. Without it, any moment outside the conditions does.</summary>
    public StepGrace? Grace { get; init; }
}

/// <summary>
/// Once a step's hold has begun, its conditions may lapse for up to <see cref="Seconds"/> at a time, as long as the wider
/// limits in <see cref="Within"/> still hold. The lapse counts toward the hold. Longer, or outside the wider limits, and the hold starts again.
/// </summary>
public sealed record StepGrace
{
    public required double Seconds { get; init; }
    public required IReadOnlyList<ConditionSpec> Within { get; init; }
}
