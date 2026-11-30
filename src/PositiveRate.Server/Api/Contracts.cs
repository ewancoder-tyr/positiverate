using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

// What the API sends and accepts. The web app's types are generated from these, so the two can't drift apart.

/// <summary>
/// Everything the web app needs to show and fly one course: what it says about itself, its stages, every lesson in its place, and the exercises that grade the flown ones.
/// Lessons are the course in order. Practice are the lessons beside it, which no page of the course lists.
/// </summary>
/// <param name="Checklists">The course's checklists. Left out when it has none.</param>
/// <param name="Theory">The course's theory topics. Left out when it has none.</param>
/// <param name="Reference">The course's reference page. Left out when it has none.</param>
public sealed record SyllabusResponse(
    CourseManifest Manifest, Course Course, IReadOnlyList<PlacedLesson> Lessons, IReadOnlyList<PlacedLesson> Practice, IReadOnlyCollection<ExerciseSpec> Exercises,
    CourseChecklists? Checklists = null, CoursePage? Reference = null, IReadOnlyList<TheoryTopic>? Theory = null);

public sealed record LiveAttempt(
    string Id,
    string CourseId,
    string ExerciseId,
    double ElapsedS,
    // Which try at the part being flown this is, from 1.
    int TryNumber,
    // The current try is complete and waits for the student, who flies on freely until they start the part again, go to another, or end.
    // Only a part that fails a system waits, and a lesson just passed when the recording ends by itself: any other try is followed by the next at once.
    bool Done,
    bool AutoEnd,
    double? AutoEndInS,
    GradeResult? Grade,
    // Where the student is in each task's prompts. Null until the first grade, a second into the recording.
    IReadOnlyList<TaskGuide>? Guide,
    // The part of the exercise being flown. Grade and Guide hold only its tasks.
    string PartId,
    IReadOnlyList<LivePart> Parts,
    // The step of the mastery ladder the current try is flown at, 1 to 5. At 5 the result is kept for the debrief.
    int Level = 1,
    // A drill of the Practice tab, which starts again by itself: the scores of its tries in this recording so far, oldest first. Null for any other lesson.
    IReadOnlyList<double>? DrillScores = null,
    // How the try before this one ended. Null before the first has ended, and at the top level.
    LastTry? Last = null,
    // The highest level at which every part has been passed in this recording, earlier sittings included. Zero until the lesson is passed.
    int PassedLevel = 0,
    // Help in flight is on: the instructor names a missed target, and the view shows the step's targets, readings, hold, and what was missed.
    // Off, only what the instructor called is shown. Off in an unaided exercise until the student turns it on, and always at the top level. Grading is the same.
    bool Help = true);

/// <summary>
/// How one part of the exercise stands in the recording in progress. Passed is at the level being flown now, or above; BestLevel the highest it was passed at, zero when never.
/// Score is the best so far, null until a try at it has been graded.
/// </summary>
public sealed record LivePart(string PartId, int Tries, bool Passed, double? Score, int BestLevel = 0);

/// <summary>
/// A try that has just ended, at this part and level, with its result, and what it failed: empty when passed.
/// Noted: passed with a check only within its relaxed limits.
/// </summary>
public sealed record LastTry(string PartId, int Level, bool Passed, double Score, IReadOnlyList<Missed> Missed, bool Noted = false);

/// <summary>One thing a try failed, as the debrief's assessment states it: the task, the item, its standard, and what was recorded. A broken recording is one with only a label.</summary>
public sealed record Missed(string Task, string Label, string? Expected = null, string? Actual = null);

/// <summary>What is happening right now for one student: the connection, a few readings, the recording in progress, and what the instructor has said.</summary>
public sealed record LiveState(
    bool Connected,
    string? FlightId = null,
    string? Aircraft = null,
    double? SimTimeS = null,
    double? AirspeedKt = null,
    double? PitchDeg = null,
    double? BankDeg = null,
    double? VerticalSpeedFpm = null,
    string? AirportIdent = null,
    string? RunwayName = null,
    double? CenterlineOffsetM = null,
    double? FuelKg = null,
    bool? OnGround = null,
    SetUpResultMessage? SetUp = null,
    // What the last change of weather did.
    WeatherResultMessage? Weather = null,
    // Set only when a system could not be failed or repaired for the recording.
    FailureResultMessage? Failure = null,
    // What the last request for a new flight at a lesson's own place did.
    StartFlightResultMessage? StartFlight = null,
    LiveAttempt? Attempt = null,
    IReadOnlyList<Prompt>? Prompts = null,
    // How many times the student has pressed something that changes what the instructor is talking about: a line said before the latest press is cut off.
    int Press = 0,
    // Raised whenever the student's progress or preferences change, on any device: the sign to read them again.
    int StudentVersion = 0,
    // Which device has the controls, as the device asking sees it.
    ControlState? Control = null);

/// <summary>
/// Open: the school listens for other devices at all. Urls: where another device can open it, this computer's addresses on the network.
/// </summary>
public sealed record DevicesResponse(bool Open, IReadOnlyList<string> Urls);

/// <summary>
/// Cues has the instructor name a target that is missed. Level is the step of the mastery ladder to begin at: no higher than one above the highest the student has passed.
/// Climb takes a passed lesson on by itself one level up; the student turns it off by hiding the mastery ladder.
/// AllowFailures is the student's agreement that the school fails systems of the aircraft during the recording: an exercise that does is refused without it.
/// </summary>
/// <summary>
/// Confirmed is the student's word that the sim may load a new flight at the lesson's own place: the flight they have is replaced, so it is refused without it.
/// </summary>
public sealed record StartPlaceRequest(bool Confirmed = false);

public sealed record StartAttemptRequest(bool AutoEnd = false, string? PartId = null, bool Cues = false, int Level = 1, bool AllowFailures = false, bool Climb = false);

/// <summary>Continues a finished recording at this part, on the flight now connected, at the first level its parts haven't all been passed at.</summary>
public sealed record ResumeRequest(string PartId, bool AutoEnd = false, bool Cues = false, bool AllowFailures = false, bool Climb = false);

/// <summary>PartId left out starts the part being flown again. Either way at the level being flown.</summary>
public sealed record NewTryRequest(string? PartId = null);

public sealed record AutoEndRequest(bool Enabled);

/// <summary>Turns help in flight on or off for the recording in progress.</summary>
public sealed record HelpRequest(bool Enabled);

public sealed record SkipStepRequest(string TaskId, string StepId);

public sealed record IdResponse(string Id);

/// <summary>
/// PartsPassed lists the parts of the exercise this recording passed, with the student's marks counted, and PartScores gives the score of each of those.
/// PartsFlown lists every part it has a try at, passed or not.
/// </summary>
public sealed record AttemptSummary(
    string Id, DateTimeOffset StartedAt, double Score, int Tries, bool AssessedPassed, bool Passed, int WaivedCount, int SyllabusVersion, string GraderVersion,
    IReadOnlyList<string> PartsPassed, IReadOnlyDictionary<string, double> PartScores, IReadOnlyList<string> PartsFlown,
    // The flight it was made on. A recording can be continued only while that flight is the one connected.
    string FlightId,
    // The step of the mastery ladder it was graded at.
    int Level = 1,
    // Passed at the top level with a score of 100 and no lapse outside the targets (Mastery.Captain).
    bool Captain = false,
    // A check passed only within its relaxed limits: a pass with notes (GradeNotes).
    bool Noted = false);

public sealed record AttemptDetail(
    string Id,
    string CourseId,
    string ExerciseId,
    AttemptStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    double StartSimS,
    // The flight it was made on. A recording can be continued only while that flight is the one connected.
    string FlightId,
    // The aircraft as the sim named it when the flight was connected.
    string? Aircraft,
    GradeResult? Grade,
    IReadOnlyList<Mark> Marks,
    // The result with the student's marks counted. The grade itself never changes.
    MarkSummary? Summary,
    // Every telemetry field this recording has readings for.
    IReadOnlyList<string> Fields,
    IReadOnlyList<ChartSample> Samples,
    // The numbers of the tries a debrief lists: not the ones left before their part was finished (TriesToRead).
    IReadOnlyList<int> ShownTries,
    // How many times it was begun or continued. Each is stored by itself, and they are shown here as one.
    int Sittings = 1,
    // Whether the telemetry of every sitting is still kept. A backup restored without replays leaves it out: the grade stays, the replay and grading again do not.
    bool TelemetryKept = true);

public sealed record MarksResponse(IReadOnlyList<Mark> Marks, MarkSummary Summary);

/// <summary>One recording picked for comparison, with each task's charted fields from 3 s before the task began. T counts from the task's start.</summary>
public sealed record CompareEntry(string Label, string Id, double Score, IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<SeriesPoint>>> Tasks);

public sealed record Comparison(int Count, double? Best, double? Median, double? Worst, IReadOnlyList<CompareEntry> Attempts);

public sealed record HiddenRequest(bool Hidden);

/// <summary>Confirm must be the word DELETE.</summary>
public sealed record ClearDataRequest(string Confirm);

public sealed record ClearDataResponse(int DeletedFlights, bool KeptLiveFlight);

/// <summary>How much the student's data takes on disk now, and how much a backup of it will.</summary>
public sealed record BackupSizes(
    // The progress as a database of its own: grades, exams, the logbook, settings.
    long ProgressBytes,
    // The same, as the backup holds it.
    long ProgressPackedBytes,
    // The telemetry of every flight that still has it. It is compressed already, so the backup holds it at this size.
    long ReplayBytes,
    // How many flights still have their telemetry.
    int ReplayFlights,
    // How many recordings there are, each counted once however many times it was continued.
    int Recordings,
    int Flights);

public sealed record BackupRestored(
    int Recordings,
    int Flights,
    DateTimeOffset MadeAt,
    // Flights restored without their telemetry: their recordings keep their grades and logbook lines, but have no replay and can't be graded again.
    int FlightsWithoutReplays,
    // Where what the restore replaced was kept, as a backup that can be restored in turn.
    string KeptAside);
