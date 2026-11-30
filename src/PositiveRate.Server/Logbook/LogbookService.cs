using System.Text.Json;
using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>One line of the logbook: one recording. A recording continued later is a line per sitting.</summary>
/// <param name="Id">The recording's id: its debrief opens under it.</param>
/// <param name="Lesson">The lesson's title. Null when the course or the lesson is not installed.</param>
/// <param name="FlightSeconds">The time of the whole flight the recording was made on. Not shown.</param>
/// <param name="Solo">The lesson is flown alone, so the time counts as solo toward the course's requirements.</param>
public sealed record LogEntry(
    string Id, string CourseId, string ExerciseId, string? Lesson, bool Passed, string Aircraft, long StartWallMs, string? Departure, string? Arrival,
    double Seconds, double AirborneSeconds, int Landings, double PausedSeconds, double AcceleratedSeconds, bool EndedInAir, bool Hidden,
    string FlightId, double FlightSeconds, bool Solo = false);

public sealed record AircraftTotal(string Aircraft, double Seconds);

/// <summary>Title is null when the course is not installed.</summary>
public sealed record CourseTotal(string CourseId, string? Title, double Seconds);

public sealed record LogTotals(
    double Seconds, double AirborneSeconds, int Landings, int Flights, int Airports, IReadOnlyList<AircraftTotal> PerAircraft, IReadOnlyList<CourseTotal> PerCourse);

/// <summary>How far the student is toward one requirement. Unit is "hours" or "landings".</summary>
public sealed record RequirementProgress(string Id, string Label, string Unit, double Required, double Done, string? Source = null, string? Note = null);

public sealed record CourseRequirements(string CourseId, string Title, IReadOnlyList<RequirementProgress> Items);

/// <param name="Requirements">What the installed courses ask for, each different requirement once, counted from every line that counts (<see cref="LoggedRequirements"/>).</param>
/// <param name="PerCourse">One entry for each installed course that asks for something, counted from the lines of that course that count.</param>
public sealed record Logbook(IReadOnlyList<LogEntry> Entries, LogTotals Totals, IReadOnlyList<RequirementProgress> Requirements, IReadOnlyList<CourseRequirements> PerCourse);

/// <summary>
/// The logbook counts recording time only, so a flight or an aircraft that only happened to run while the school was open is not logged.
/// Everything is derived from the telemetry. Hidden entries stay out of the totals.
/// </summary>
public sealed class LogbookService(IFlightStore flights, IAttemptStore attempts, ILogbookStore store, ITelemetryStore telemetry, AttemptSamples samples, LiveFlights live, CourseLibrary library, ShownCourses shown)
{
    public Logbook Build(string userId)
    {
        var hidden = store.HiddenLogEntries(userId);
        var aircraft = flights.ListFlights(userId).ToDictionary(f => f.Id, f => f.Aircraft);
        var flightSeconds = new Dictionary<string, double>();
        var entries = new List<LogEntry>();

        foreach (var attempt in attempts.ListFinishedAttempts(userId))
        {
            if (Stretch(attempt) is not { } flown) continue;

            if (!flightSeconds.TryGetValue(attempt.FlightId, out var whole)) flightSeconds[attempt.FlightId] = whole = WholeFlightSeconds(attempt.FlightId);
            var course = library.Find(attempt.CourseId);
            entries.Add(new LogEntry(
                attempt.Id, attempt.CourseId, attempt.ExerciseId, course?.Curriculum.Title(attempt.ExerciseId),
                attempt.Grade is { } grade && Marks.Summarize(grade, attempt.Marks).Passed,
                aircraft.GetValueOrDefault(attempt.FlightId) ?? "Unknown", flown.StartWallMs, flown.Departure, flown.Arrival,
                flown.Seconds, flown.AirborneSeconds, flown.Landings, flown.PausedSeconds, flown.AcceleratedSeconds, flown.EndedInAir, hidden.Contains(attempt.Id),
                attempt.FlightId, whole, course?.Curriculum.IsSolo(attempt.ExerciseId) ?? false));
        }

        entries.Sort((a, b) => b.StartWallMs.CompareTo(a.StartWallMs));
        var counted = entries.Where(e => !e.Hidden).ToList();
        var asked = shown.All.Select(course => (course.Id, course.Manifest.Title, Asked: course.Curriculum.Course.Requirements)).ToList();
        return new Logbook(
            entries, Totals(counted), LoggedRequirements.OfAll(asked.Select(course => (course.Id, course.Asked)), counted),
            [.. asked.Select(course => LoggedRequirements.OfCourse(course.Id, course.Title, course.Asked, counted)).OfType<CourseRequirements>()]);
    }

    public void SetHidden(string userId, string entryId, bool hidden) => store.SetLogEntryHidden(userId, entryId, hidden);

    private LogTotals Totals(List<LogEntry> counted)
    {
        var airports = counted.SelectMany(e => new[] { e.Departure, e.Arrival }).Where(a => a is not null).Distinct().Count();
        var perAircraft = counted.GroupBy(e => e.Aircraft).Select(g => new AircraftTotal(g.Key, g.Sum(e => e.Seconds))).OrderByDescending(a => a.Seconds).ToList();
        var perCourse = counted.GroupBy(e => e.CourseId).Select(g => new CourseTotal(g.Key, library.Find(g.Key)?.Manifest.Title, g.Sum(e => e.Seconds))).OrderByDescending(c => c.Seconds).ToList();
        return new LogTotals(
            counted.Sum(e => e.Seconds), counted.Sum(e => e.AirborneSeconds), counted.Sum(e => e.Landings), counted.Select(e => e.FlightId).Distinct().Count(), airports, perAircraft, perCourse);
    }

    /// <summary>
    /// A finished recording never changes, so its line is worked out once and kept. A newer logbook works it out again from the telemetry,
    /// but where a backup left the telemetry out, the kept line is shown: an entry never leaves the logbook for want of a replay.
    /// </summary>
    private RecordedStretch? Stretch(Attempt attempt)
    {
        var kept = store.GetRecordingLog(attempt.Id);
        if (kept is not null && (kept.Version == RecordedTime.Version || !samples.Kept(attempt))) return JsonSerializer.Deserialize<RecordedStretch>(kept.Json, ProtocolInfo.Json);

        var flown = RecordedTime.Of(samples.For(attempt));
        if (flown is not null) store.SaveRecordingLog(attempt.Id, RecordedTime.Version, JsonSerializer.Serialize(flown, ProtocolInfo.Json));
        return flown;
    }

    /// <summary>Kept like a recording's line, and kept as it was when the flight's telemetry is gone.</summary>
    private double WholeFlightSeconds(string flightId)
    {
        var session = live.Find(flightId);
        var kept = session is null ? store.GetLogCache(flightId) : null;
        if (kept is not null && (kept.Version == FlightLogAnalyzer.Version || !telemetry.Exists(flightId)))
            return JsonSerializer.Deserialize<List<LogEntryDraft>>(kept.Json, ProtocolInfo.Json)!.Sum(d => d.Seconds);

        session?.FlushTelemetry();
        var drafts = FlightLogAnalyzer.Analyze(telemetry.Read(flightId));
        // A flight still in the air changes with every sample, so only finished flights are kept. One with no telemetry has nothing to keep.
        if (session is null && telemetry.Exists(flightId)) store.SaveLogCache(flightId, FlightLogAnalyzer.Version, JsonSerializer.Serialize(drafts, ProtocolInfo.Json));
        return drafts.Sum(d => d.Seconds);
    }
}
