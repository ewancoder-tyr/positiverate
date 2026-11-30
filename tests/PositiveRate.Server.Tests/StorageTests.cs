using Microsoft.Data.Sqlite;
using PositiveRate.Grader;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Server.Tests;

public sealed class StorageTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 11, 11, 12, 0, 0, TimeSpan.Zero);

    private readonly string _dir = Directory.CreateTempSubdirectory("positiverate-storage").FullName;

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
    }

    private static Attempt Recording(string id) => new()
    {
        Id = id, UserId = "local", FlightId = "f", CourseId = "c", ExerciseId = "straight-level", StartSimS = 100, StartedAt = Noon, Status = AttemptStatus.Recording,
    };

    private static GradeResult Grade(double score) =>
        new("straight-level", 1, "7", "Standard", new Dictionary<string, double>(), true, score, new Integrity(true, []), []);

    private SqliteAttemptStore Attempts() => new(new SqliteDatabase(_dir));

    private SqliteFlightStore Flights() => new(new SqliteDatabase(_dir));

    private SqliteAttemptStore StoreWithFlight()
    {
        Flights().AddFlight(new Flight("f", "local", "Cessna", "test", Noon));
        return Attempts();
    }

    [Fact]
    public void A_database_is_brought_up_to_date_once_and_opens_again_unchanged()
    {
        StoreWithFlight().AddAttempt(Recording("a"));

        var reopened = Flights();

        Assert.Single(reopened.ListFlights("local"));
        Assert.Equal(Noon, reopened.ListFlights("local")[0].StartedAt);
    }

    [Fact]
    public void A_recording_cut_off_by_a_restart_is_marked_abandoned()
    {
        StoreWithFlight().AddAttempt(Recording("a"));

        Assert.Equal(AttemptStatus.Abandoned, Attempts().GetAttempt("a")!.Status);
    }

    [Fact]
    public void A_finished_attempt_keeps_its_grade_skips_tries_and_marks()
    {
        var store = StoreWithFlight();
        store.AddAttempt(Recording("a"));
        store.FinishAttempt("a", 160, Noon.AddMinutes(1), Grade(80), [new StepSkip("main", "level", 120)], [new TryStart(100, "main"), new TryStart(130, "main")]);
        store.SetMark("a", new Mark(MarkKind.Manual, 2, "main", "clearing", false));
        store.SetMark("a", new Mark(MarkKind.Manual, 2, "main", "clearing", true));
        store.SetMark("a", new Mark(MarkKind.Waiver, 1, "main", "altitude", true));
        store.RemoveMark("a", new Mark(MarkKind.Waiver, 1, "main", "altitude", true));

        var attempt = Assert.Single(store.ListFinishedAttempts("local", "c", "straight-level"));

        Assert.Equal(AttemptStatus.Finished, attempt.Status);
        Assert.Equal(80, attempt.Grade!.Score);
        Assert.Equal(160, attempt.EndSimS);
        Assert.Equal([new StepSkip("main", "level", 120)], attempt.Skips);
        Assert.Equal([new TryStart(100, "main"), new TryStart(130, "main")], attempt.TryStarts);
        Assert.Equal([new Mark(MarkKind.Manual, 2, "main", "clearing", true)], attempt.Marks);
    }

    [Fact]
    public void Discarding_removes_a_running_recording_and_never_a_finished_one()
    {
        var store = StoreWithFlight();
        store.AddAttempt(Recording("a"));
        store.AddAttempt(Recording("b"));
        store.FinishAttempt("b", 160, Noon, Grade(60), [], []);

        store.DiscardAttempt("a");
        store.DiscardAttempt("b");

        Assert.Null(store.GetAttempt("a"));
        Assert.Equal(AttemptStatus.Finished, store.GetAttempt("b")!.Status);
    }

    [Fact]
    public void Deleting_an_attempt_takes_its_marks_and_replaced_grades_with_it()
    {
        var store = StoreWithFlight();
        store.AddAttempt(Recording("a"));
        store.FinishAttempt("a", 160, Noon, Grade(60), [], []);
        store.ReplaceGrade("a", Grade(90), Noon.AddDays(1));

        store.DeleteAttempt("a");

        Assert.Null(store.GetAttempt("a"));
        using var connection = new SqliteConnection($"Data Source={Path.Combine(_dir, "school.db")}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM replaced_grades WHERE attempt_id = 'a'";
        Assert.Equal(0L, command.ExecuteScalar());
    }

    [Fact]
    public void A_regrade_keeps_the_grade_it_replaces()
    {
        var store = StoreWithFlight();
        store.AddAttempt(Recording("a"));
        store.FinishAttempt("a", 160, Noon, Grade(60), [], []);

        store.ReplaceGrade("a", Grade(90), Noon.AddDays(1));

        Assert.Equal(90, store.GetAttempt("a")!.Grade!.Score);
        using var connection = new SqliteConnection($"Data Source={Path.Combine(_dir, "school.db")}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT json_extract(grade_json, '$.score') FROM replaced_grades WHERE attempt_id = 'a'";
        Assert.Equal(60.0, Convert.ToDouble(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture));
    }
}
