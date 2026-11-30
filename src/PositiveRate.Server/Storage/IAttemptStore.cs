using PositiveRate.Grader;

namespace PositiveRate.Server;

public interface IAttemptStore
{
    void AddAttempt(Attempt attempt);
    void FinishAttempt(string id, double endSimS, DateTimeOffset finishedAt, GradeResult grade, IReadOnlyList<StepSkip> skips, IReadOnlyList<TryStart> tryStarts);

    /// <summary>Removes only a recording still running. A finished one is never removed this way.</summary>
    void DiscardAttempt(string id);

    /// <summary>Removes a recording with its grades and marks, whatever its state. The flight's telemetry is not touched.</summary>
    void DeleteAttempt(string id);

    /// <summary>Keeps the grade it replaces, so an old result stays explainable.</summary>
    void ReplaceGrade(string id, GradeResult grade, DateTimeOffset replacedAt);
    Attempt? GetAttempt(string id);

    /// <summary>Every course, newest first.</summary>
    IReadOnlyList<Attempt> ListFinishedAttempts(string userId);

    /// <summary>Newest first. Without an exercise, all of the course's.</summary>
    IReadOnlyList<Attempt> ListFinishedAttempts(string userId, string courseId, string? exerciseId = null);

    /// <summary>Replaces any earlier mark on the same item.</summary>
    void SetMark(string attemptId, Mark mark);
    void RemoveMark(string attemptId, Mark mark);
}
