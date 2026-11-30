namespace PositiveRate.Server;

/// <summary>What the student says went wrong, and what they chose to send with it.</summary>
/// <param name="AttemptId">The recording to put into the report, finished or still running. Null: none.</param>
/// <param name="Page">The page of the school they were on.</param>
public sealed record ProblemReportRequest(string Description, string? AttemptId = null, string? Page = null);

/// <summary>A recording the student can put into a report.</summary>
/// <param name="Title">The lesson's title. Null when its course is gone.</param>
public sealed record ReportableRecording(string Id, string CourseId, string ExerciseId, string? Title, DateTimeOffset StartedAt, bool Running);

/// <summary>What the report dialog offers.</summary>
/// <param name="SendsTo">The host a report is sent to when the student asks for that. Null when this school sends none, and a report is only a file.</param>
/// <param name="Recordings">The one in progress first, then the latest finished ones.</param>
public sealed record ReportChoices(string? SendsTo, IReadOnlyList<ReportableRecording> Recordings);

/// <param name="Id">The name the report was kept under where it was sent, to quote when writing about it.</param>
public sealed record ReportSent(string Id);

public sealed record ReportedCourse(string Id, string Title, int Version);

/// <summary>What a report says about itself and where it was made, in <see cref="ReportArchive.AboutEntry"/>.</summary>
/// <param name="Format">The layout of the archive.</param>
/// <param name="School">The school's version.</param>
/// <param name="RecordingId">The recording in the report. Null when there is none.</param>
/// <param name="InProgress">The recording was still running: the report holds it up to that moment, written as if it ended there.</param>
/// <param name="Courses">Every course installed.</param>
public sealed record ProblemReport(
    int Format,
    DateTimeOffset MadeAt,
    string School,
    string System,
    string Description,
    string? Page,
    string? RecordingId,
    bool InProgress,
    string? CourseId,
    string? ExerciseId,
    string? Aircraft,
    string Grader,
    int Protocol,
    ProfileSettings Strictness,
    IReadOnlyList<ReportedCourse> Courses);

/// <summary>
/// The layout of a problem report: one zip that is a small data folder of the school. Unpacked and given to a school as its data folder
/// (with <see cref="CoursesFolder"/> as its courses), it shows the recording exactly as the student had it, and can grade it again.
/// </summary>
public static class ReportArchive
{
    public const int CurrentFormat = 1;
    public const string AboutEntry = "report.json";

    /// <summary>The student's words alone, to read without opening anything else.</summary>
    public const string DescriptionEntry = "description.txt";

    /// <summary>The school's database with only the report's recording in it.</summary>
    public const string DatabaseEntry = "school.db";

    /// <summary>What the flight connected at that moment looked like to the school: its latest sample, the recording's live state, the last lines said.</summary>
    public const string LiveEntry = "live.json";
    public const string CoursesFolder = "courses";

    public static string TelemetryEntry(string flightId) => $"telemetry/{flightId}.jsonl.gz";
}
