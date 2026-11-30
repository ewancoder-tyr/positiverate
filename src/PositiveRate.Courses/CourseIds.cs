using System.Text.RegularExpressions;

namespace PositiveRate.Courses;

/// <summary>Ids of courses, lessons, exercises, and exams. Each is part of a web address, so it is plain and names one thing.</summary>
public static partial class CourseIds
{
    public const string Rule = "must be lower-case letters, digits, and hyphens";

    public static bool IsPlain(string id) => Plain().IsMatch(id);

    /// <param name="what">What one of them is called in the message, such as "lesson".</param>
    /// <exception cref="InvalidDataException">An id isn't plain, or two things have the same one.</exception>
    public static Dictionary<string, T> ById<T>(IEnumerable<T> things, Func<T, string> id, string what)
    {
        var byId = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var thing in things)
        {
            if (!IsPlain(id(thing))) throw new InvalidDataException($"The {what} id '{id(thing)}' {Rule}.");
            if (!byId.TryAdd(id(thing), thing)) throw new InvalidDataException($"The {what} '{id(thing)}' is there twice.");
        }
        return byId;
    }

    [GeneratedRegex("^[a-z0-9]+(-[a-z0-9]+)*$")]
    private static partial Regex Plain();
}
