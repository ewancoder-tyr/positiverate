namespace PositiveRate.Exams;

/// <summary>Grades answers against an exam. A pure function: the same exam and answers always give the same result.</summary>
public static class ExamGrader
{
    /// <exception cref="ExamAnswersException">The answers don't belong to this exam as it is now.</exception>
    public static ExamResult Grade(Exam exam, ExamAnswers answers)
    {
        if (answers.Version != exam.Version) throw new ExamAnswersException("The exam has changed since these answers were given.");
        var questions = exam.Questions.ToDictionary(q => q.Id);
        foreach (var (id, chosen) in answers.Chosen)
        {
            if (!questions.TryGetValue(id, out var question)) throw new ExamAnswersException($"The exam has no question '{id}'.");
            if (chosen.FirstOrDefault(c => question.Options.All(o => o.Id != c)) is { } unknown) throw new ExamAnswersException($"Question '{id}' has no option '{unknown}'.");
            if (!question.Multiple && chosen.Distinct().Count() > 1) throw new ExamAnswersException($"Question '{id}' takes one answer.");
        }

        var results = exam.Questions.Select(q => Grade(q, answers.Chosen.GetValueOrDefault(q.Id) ?? [], Seconds(answers, q.Id))).ToList();
        var correct = results.Count(r => r.Correct);
        var topics = results.Where(r => r.Topic is not null).GroupBy(r => r.Topic!)
            .Select(g => new TopicResult(g.Key, g.Count(r => r.Correct), g.Count())).ToList();
        return new ExamResult(exam.Id, exam.Version, correct, results.Count, correct * 100 / results.Count, exam.PassPercent,
            Passes(correct, results.Count, exam.PassPercent), results, topics, answers.Seconds is null ? null : results.Sum(r => r.Seconds ?? 0));
    }

    /// <summary>Whole numbers only, so a pass never hangs on rounding.</summary>
    public static bool Passes(int correct, int total, int passPercent) => correct * 100 >= passPercent * total;

    /// <summary>The time kept for a question. Times for questions the exam doesn't have are ignored: they change no grade.</summary>
    private static double? Seconds(ExamAnswers answers, string questionId) =>
        answers.Seconds?.TryGetValue(questionId, out var seconds) == true && double.IsFinite(seconds) ? Math.Max(0, seconds) : null;

    private static QuestionResult Grade(ExamQuestion question, IReadOnlyList<string> chosen, double? seconds)
    {
        var options = question.Options.Select(o => new OptionResult(o.Id, o.Text, o.Correct, chosen.Contains(o.Id))).ToList();
        return new QuestionResult(question.Id, question.Text, question.Multiple, chosen.Count > 0, options.All(o => o.Correct == o.Chosen), options, question.Topic, question.Why, seconds);
    }
}
