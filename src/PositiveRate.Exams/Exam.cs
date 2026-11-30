namespace PositiveRate.Exams;

/// <summary>
/// A written exam: questions that are answered by choosing among options, and the share of them that must be right to pass.
/// It knows nothing about who sits it, where it is kept, or what passing it opens: that belongs to whoever uses this library.
/// </summary>
/// <param name="Id">The name it is asked for and its sittings are kept by.</param>
/// <param name="Version">Raised whenever a change alters what a set of answers scores, so an old result says which exam produced it.</param>
/// <param name="PassPercent">The share of the questions, from 1 to 100, that must be answered correctly.</param>
public sealed record Exam(string Id, string Title, int Version, int PassPercent, IReadOnlyList<ExamQuestion> Questions, string? Intro = null);

/// <summary>
/// One question. With one correct option the candidate chooses one. With several, they choose every one that applies,
/// and the question is right only when exactly those are chosen.
/// </summary>
/// <param name="Id">Unique in its exam. Answers are given by it, so the questions can be asked in any order.</param>
/// <param name="Topic">The subject it belongs to. A result counts the correct answers of each topic.</param>
/// <param name="Why">The explanation shown with the result, whether the answer was right or wrong.</param>
public sealed record ExamQuestion(string Id, string Text, IReadOnlyList<ExamOption> Options, string? Topic = null, string? Why = null)
{
    public bool Multiple => Options.Count(o => o.Correct) > 1;
}

/// <param name="Id">Unique in its question. Answers are given by it, so the options can be shown in any order.</param>
public sealed record ExamOption(string Id, string Text, bool Correct = false);
