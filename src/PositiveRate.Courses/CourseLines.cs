namespace PositiveRate.Courses;

/// <param name="Engine">True for a line the school says in every course (a verdict, a score, a cue), which the course did not write.</param>
public sealed record CourseLine(string Text, bool Engine)
{
    /// <summary>The name of the line's audio file, without the extension.</summary>
    public string File => LineAudio.FileName(Text);
}

/// <summary>
/// Everything a school can say while a course is flown, so everything a voice of the course may record: the course's prompts and
/// the school's lines. Sorted by text, so a list made twice is the same list.
/// </summary>
public static class CourseLines
{
    /// <param name="engineLines">What the school says in every course.</param>
    public static IReadOnlyList<CourseLine> Of(CoursePackage course, IReadOnlySet<string> engineLines)
    {
        return [.. course.Prompts.Union(engineLines).Order(StringComparer.Ordinal).Select(text => new CourseLine(text, !course.Prompts.Contains(text)))];
    }

    /// <summary>The audio file names of the course's lines, without the extension.</summary>
    public static IReadOnlySet<string> Names(CoursePackage course, IReadOnlySet<string> engineLines) =>
        Of(course, engineLines).Select(line => line.File).ToHashSet(StringComparer.Ordinal);
}
