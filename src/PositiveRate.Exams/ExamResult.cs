namespace PositiveRate.Exams;

/// <summary>
/// A graded set of answers. It carries the text of every question and option, so it can be read on its own,
/// also after the exam has been changed or removed.
/// </summary>
/// <param name="Percent">The share answered correctly, rounded down, so it never shows a pass that wasn't one.</param>
public sealed record ExamResult(
    string ExamId, int Version, int Correct, int Total, int Percent, int PassPercent, bool Passed,
    IReadOnlyList<QuestionResult> Questions, IReadOnlyList<TopicResult> Topics,
    // The time spent on all the questions together. Null when no time was kept.
    double? Seconds = null);

/// <param name="Seconds">How long the question was on show. Null when no time was kept.</param>
public sealed record QuestionResult(string Id, string Text, bool Multiple, bool Answered, bool Correct, IReadOnlyList<OptionResult> Options, string? Topic = null, string? Why = null, double? Seconds = null);

public sealed record OptionResult(string Id, string Text, bool Correct, bool Chosen);

/// <summary>How one topic went. Questions with no topic are counted in none.</summary>
public sealed record TopicResult(string Topic, int Correct, int Total);
