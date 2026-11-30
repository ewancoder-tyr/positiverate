using PositiveRate.Grader;
using PositiveRate.Host;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Server.Tests;

public class ContractsTests
{
    /// <summary>Everything the web app sends or receives. Types they refer to are found from here.</summary>
    private static readonly Type[] Roots =
    [
        typeof(ErrorResponse), typeof(SyllabusResponse), typeof(LiveState), typeof(StartAttemptRequest), typeof(AutoEndRequest), typeof(SkipStepRequest),
        typeof(IdResponse), typeof(AttemptSummary), typeof(AttemptDetail), typeof(MarksResponse), typeof(SeriesPoint), typeof(ReplaySample), typeof(Comparison),
        typeof(HiddenRequest), typeof(ClearDataRequest), typeof(ClearDataResponse), typeof(BackupSizes), typeof(BackupRestored), typeof(ProblemReportRequest), typeof(ReportChoices), typeof(ReportSent), typeof(ProfileSettings), typeof(Logbook),
        typeof(XPlaneFolderStatus), typeof(XPlaneFolderRequest), typeof(HostInfo),
        typeof(StudentState), typeof(LessonDoneRequest), typeof(DevicesResponse), typeof(VoiceInfo), typeof(SkillStanding), typeof(MasteryStanding), typeof(ResumeRequest), typeof(NewTryRequest),
        typeof(ExamStanding), typeof(PositiveRate.Exams.ExamAnswers), typeof(SittingDetail), typeof(CoursesResponse), typeof(CourseInstallResult), typeof(CatalogResponse), typeof(CourseVoiceChoice), typeof(VoiceInstallResult), typeof(EngineInfo), typeof(CourseVoiceResponse), typeof(VoicingState),
    ];

    private static string File_()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(dir!.FullName, "PositiveRate.slnx"))) dir = dir.Parent;
        return Path.Combine(dir.FullName, "web", "projects", "school", "src", "app", "api", "contracts.ts");
    }

    [Fact]
    public void The_web_apps_types_match_the_servers()
    {
        var generated = TypeScriptContracts.Generate(Roots);
        if (Environment.GetEnvironmentVariable("UPDATE_SNAPSHOTS") == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File_())!);
            File.WriteAllText(File_(), generated);
        }

        Assert.True(File.Exists(File_()) && File.ReadAllText(File_()) == generated,
            "web/projects/school/src/app/api/contracts.ts is out of date. Run: UPDATE_SNAPSHOTS=1 dotnet test tests/PositiveRate.Server.Tests --filter Contracts");
    }

    [Fact]
    public void Every_telemetry_field_keeps_its_name()
    {
        // Recordings are kept for good and read by name, so a field may be added but never renamed or removed.
        string[] early = ["simTimeS", "wallTimeMs", "latitudeDeg", "longitudeDeg", "altitudeFtMsl", "heightFtAgl", "airspeedKt", "pitchDeg", "bankDeg", "headingDegTrue", "onGround", "paused", "simRate"];

        Assert.All(early, name => Assert.NotNull(TelemetryField.Find(name)));
    }
}
