namespace PositiveRate.Authoring;

/// <summary>A refused request, with a message written for the author and the HTTP status that says what kind.</summary>
public sealed class AuthoringException(int statusCode, string message) : Exception(message)
{
    public int StatusCode { get; } = statusCode;

    public static AuthoringException Invalid(string message) => new(400, message);

    public static AuthoringException NotFound() => new(404, "There is no such course being worked on.");

    public static AuthoringException Conflict(string message) => new(409, message);
}
