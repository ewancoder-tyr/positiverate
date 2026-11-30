namespace PositiveRate.Server;

public interface ICurrentUser
{
    string UserId { get; }
}

/// <summary>The only user when the school runs on the student's own machine, without login.</summary>
public sealed class LocalUser : ICurrentUser
{
    public string UserId => "local";
}

/// <summary>The one place that decides who may see or change a record.</summary>
public static class Access
{
    /// <summary>The attempt, if it is this user's. Someone else's attempt is reported exactly like one that doesn't exist.</summary>
    public static Attempt Owned(Attempt? attempt, string userId) =>
        attempt is not null && attempt.UserId == userId ? attempt : throw new NotFoundException();
}
