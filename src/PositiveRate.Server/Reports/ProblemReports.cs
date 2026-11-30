using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

public sealed record ReportFile(Stream Archive, string FileName);

/// <summary>
/// A problem as one file, saved for the student or, on their press, sent to <see cref="ReportAddress"/>. It holds their words, the recording they chose
/// cut out of its flight, the course as they have it, and the versions of everything that graded it (<see cref="ReportArchive"/>).
/// Nothing else of theirs is in it: no progress, no logbook, no name. Making one changes nothing, so it is allowed while an exercise is being recorded.
/// </summary>
public sealed class ProblemReports(IBackupStore store, ITelemetryStore telemetry, IAttemptStore attempts, RecordingChains chains, LiveFlights live, CourseLibrary library, ProfileService profiles, ReportAddress address, ReportSender sender, IConfiguration config, TimeProvider time)
{
    public const int MaxDescription = 5000;

    /// <summary>How many finished recordings the dialog offers.</summary>
    private const int Offered = 20;

    /// <summary>Sim seconds of the flight kept before and after the recording: what led up to it is often the problem.</summary>
    private const double BeforeS = 60;
    private const double AfterS = 10;

    private readonly string _dataDir = Path.GetFullPath(config["Storage:DataDir"] ?? throw new InvalidOperationException("Storage:DataDir is required."));

    public ReportChoices Choices(string userId)
    {
        var running = live.ForUser(userId)?.RecordingSoFar();
        var finished = RecordingChain.Of(attempts.ListFinishedAttempts(userId), library.SpecOf).Take(Offered).Select(c => Offer(c.First, false));
        return new ReportChoices(address.Inbox?.Host, [.. running is null ? [] : new[] { Offer(running, true) }, .. finished]);
    }

    /// <summary>Makes the report and sends it. Nothing of it stays in the school.</summary>
    /// <exception cref="ReportNotSentException">It was not taken where reports go.</exception>
    public async Task<ReportSent> SendAsync(string userId, ProblemReportRequest request, CancellationToken ct)
    {
        await using var report = Write(userId, request).Archive;
        return new ReportSent(await sender.SendAsync(report, ct));
    }

    /// <exception cref="InvalidRequestException">Nothing is described, or far too much.</exception>
    /// <exception cref="NotFoundException">There is no such recording.</exception>
    public ReportFile Write(string userId, ProblemReportRequest request)
    {
        var description = request.Description?.Trim() ?? "";
        if (description.Length == 0) throw new InvalidRequestException("Describe what went wrong first.");
        if (description.Length > MaxDescription) throw new InvalidRequestException($"A description is at most {MaxDescription} characters.");

        var session = live.ForUser(userId);
        var running = session?.RecordingSoFar();
        var sittings = request.AttemptId is { } id ? Sittings(userId, id, running) : [];
        var first = sittings.Count > 0 ? sittings[0] : null;
        var course = first is null ? null : library.Find(first.CourseId);
        var about = new ProblemReport(
            ReportArchive.CurrentFormat, time.GetUtcNow(), SchoolVersion, RuntimeInformation.OSDescription, description, request.Page,
            first?.Id, sittings.Any(s => s.Id == running?.Id), first?.CourseId, first?.ExerciseId,
            (first is null ? null : telemetry.ReadHeader(sittings[^1].FlightId)?.Aircraft) ?? session?.Flight.Aircraft,
            ExerciseGrader.Version, ProtocolInfo.Version, profiles.Get(userId),
            [.. library.Courses.OrderBy(c => c.Id, StringComparer.Ordinal).Select(c => new ReportedCourse(c.Id, c.Manifest.Title, c.Manifest.Version))]);

        Directory.CreateDirectory(_dataDir);
        var work = Path.Combine(_dataDir, $"report-{Guid.NewGuid():N}.tmp");
        var file = new FileStream(work + ".zip", FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose);
        try
        {
            Directory.CreateDirectory(work);
            using (var zip = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
            {
                AddJson(zip, ReportArchive.AboutEntry, about);
                using (var text = new StreamWriter(zip.CreateEntry(ReportArchive.DescriptionEntry, CompressionLevel.Optimal).Open())) text.Write(description);
                if (session is not null) AddJson(zip, ReportArchive.LiveEntry, session.Snapshot());
                if (sittings.Count > 0)
                {
                    var database = Path.Combine(work, ReportArchive.DatabaseEntry);
                    store.WriteRecordings(sittings, database);
                    zip.CreateEntryFromFile(database, ReportArchive.DatabaseEntry, CompressionLevel.Optimal);
                    foreach (var flight in sittings.GroupBy(s => s.FlightId)) AddTelemetry(zip, flight.Key, [.. flight]);
                }

                if (course is not null) ReportCourseFiles.Add(zip, course);
            }

            file.Position = 0;
            return new ReportFile(file, $"positiverate-report-{time.GetLocalNow():yyyy-MM-dd-HHmm}.zip");
        }
        catch
        {
            file.Dispose();
            throw;
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(work)) Directory.Delete(work, recursive: true);
        }
    }

    private static string SchoolVersion =>
        typeof(ProblemReports).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "unknown";

    /// <summary>Every sitting of the recording, the one still running last, as <see cref="FlightSession.RecordingSoFar"/> gives it.</summary>
    private IReadOnlyList<Attempt> Sittings(string userId, string attemptId, Attempt? running)
    {
        if (running?.Id != attemptId) return chains.Containing(userId, attemptId).Sittings;

        return running.ContinuesId is { } earlier && attempts.GetAttempt(earlier) is not null ? [.. chains.Containing(userId, earlier).Sittings, running] : [running];
    }

    /// <summary>The flight's telemetry from a little before the first of its sittings to a little after the last.</summary>
    private void AddTelemetry(ZipArchive zip, string flightId, IReadOnlyList<Attempt> sittings)
    {
        live.Find(flightId)?.FlushTelemetry();
        if (!telemetry.Exists(flightId)) return;

        var stretch = new FlightStretch(flightId, sittings.Min(s => s.StartSimS) - BeforeS, sittings.Max(s => s.EndSimS ?? double.PositiveInfinity) + AfterS);
        // Compressed already.
        using var entry = zip.CreateEntry(ReportArchive.TelemetryEntry(flightId), CompressionLevel.NoCompression).Open();
        telemetry.CopyStretch(stretch, entry);
    }

    private ReportableRecording Offer(Attempt first, bool running) =>
        new(first.Id, first.CourseId, first.ExerciseId, library.Find(first.CourseId)?.Curriculum.Title(first.ExerciseId), first.StartedAt, running);

    private static void AddJson<T>(ZipArchive zip, string name, T value)
    {
        using var stream = zip.CreateEntry(name, CompressionLevel.Optimal).Open();
        JsonSerializer.Serialize(stream, value, ProtocolInfo.Json);
    }
}
