using System.Text.Json.Serialization;
using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

[JsonConverter(typeof(KebabEnumConverter<AttemptStatus>))]
public enum AttemptStatus
{
    Recording,
    Finished,
    /// <summary>The server stopped while it was recording, so it was never graded.</summary>
    Abandoned,
}

/// <summary>One connection from a connector: the unit raw telemetry is kept in.</summary>
public sealed record Flight(string Id, string UserId, string? Aircraft, string Source, DateTimeOffset StartedAt, DateTimeOffset? EndedAt = null);

/// <summary>One recording of an exercise (one sitting), with its grade and everything needed to grade it again.</summary>
public sealed record Attempt
{
    public required string Id { get; init; }
    public required string UserId { get; init; }
    public required string FlightId { get; init; }

    /// <summary>An exercise id means something only within its course.</summary>
    public required string CourseId { get; init; }
    public required string ExerciseId { get; init; }

    /// <summary>Sim time of the last sample before the recording: it holds the samples after this, up to and including EndSimS.</summary>
    public required double StartSimS { get; init; }
    public double? EndSimS { get; init; }
    public required DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? FinishedAt { get; init; }
    public required AttemptStatus Status { get; init; }
    public GradeResult? Grade { get; init; }

    /// <summary>Steps the student moved past by hand. Needed to grade the recording again the same way.</summary>
    public IReadOnlyList<StepSkip> Skips { get; init; } = [];

    /// <summary>When each try began, and at which part. The first try begins with the recording.</summary>
    public IReadOnlyList<TryStart> TryStarts { get; init; } = [];
    public IReadOnlyList<Mark> Marks { get; init; } = [];

    /// <summary>
    /// The earlier recording this one continues. Each sitting is stored as its own recording, on whatever flight it was made,
    /// and the ones linked this way are shown and graded as one (<see cref="RecordingChain"/>).
    /// </summary>
    public string? ContinuesId { get; init; }

    /// <summary>The stretch of its flight's telemetry the recording holds: all that the recording and replay modules need to know of it.</summary>
    public FlightStretch Stretch() => new(FlightId, StartSimS, EndSimS ?? double.PositiveInfinity);
}
