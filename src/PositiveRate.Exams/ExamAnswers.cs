namespace PositiveRate.Exams;

/// <param name="Version">The version of the exam the answers were given to, as the paper said it.</param>
/// <param name="Chosen">The ids of the options chosen, by question id. A question left out counts as not answered.</param>
/// <param name="Seconds">How long each question was on show, by question id, where whoever asked the questions kept time. It is recorded with the result and never judged.</param>
public sealed record ExamAnswers(int Version, IReadOnlyDictionary<string, IReadOnlyList<string>> Chosen, IReadOnlyDictionary<string, double>? Seconds = null);

/// <summary>The answers can't be graded against this exam: they are for another version, or name a question or an option it doesn't have.</summary>
public sealed class ExamAnswersException(string message) : Exception(message);
