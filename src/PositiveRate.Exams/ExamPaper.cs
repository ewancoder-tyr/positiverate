namespace PositiveRate.Exams;

/// <summary>An exam as the candidate may see it before answering: every question and option, and nothing that tells which is correct.</summary>
public sealed record ExamPaper(string Id, string Title, int Version, int PassPercent, IReadOnlyList<PaperQuestion> Questions, string? Intro = null)
{
    public static ExamPaper Of(Exam exam) => new(exam.Id, exam.Title, exam.Version, exam.PassPercent,
        [.. exam.Questions.Select(q => new PaperQuestion(q.Id, q.Text, q.Multiple, [.. q.Options.Select(o => new PaperOption(o.Id, o.Text))], q.Topic))], exam.Intro);
}

public sealed record PaperQuestion(string Id, string Text, bool Multiple, IReadOnlyList<PaperOption> Options, string? Topic = null);

public sealed record PaperOption(string Id, string Text);
