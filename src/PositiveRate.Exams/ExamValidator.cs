namespace PositiveRate.Exams;

/// <summary>Finds what is wrong with an exam as written, so a faulty one is refused when it is loaded and not when someone sits it.</summary>
public static class ExamValidator
{
    public static IEnumerable<string> Problems(Exam exam)
    {
        if (string.IsNullOrWhiteSpace(exam.Id)) yield return "The exam has no id.";
        if (string.IsNullOrWhiteSpace(exam.Title)) yield return "The exam has no title.";
        if (exam.Version < 1) yield return "The version must be 1 or more.";
        if (exam.PassPercent is < 1 or > 100) yield return "The pass mark must be from 1 to 100 percent.";
        if (exam.Questions.Count == 0) yield return "The exam has no questions.";
        foreach (var id in Repeated(exam.Questions.Select(q => q.Id))) yield return $"Question id '{id}' is used twice.";

        foreach (var question in exam.Questions)
        {
            if (string.IsNullOrWhiteSpace(question.Id) || string.IsNullOrWhiteSpace(question.Text)) yield return $"Question '{question.Id}' needs an id and a text.";
            if (question.Options.Count < 2) yield return $"Question '{question.Id}' needs at least two options.";
            if (!question.Options.Any(o => o.Correct)) yield return $"Question '{question.Id}' has no correct option.";
            if (question.Options.Count > 0 && question.Options.All(o => o.Correct)) yield return $"Every option of question '{question.Id}' is correct, so it asks nothing.";
            if (question.Options.Any(o => string.IsNullOrWhiteSpace(o.Id) || string.IsNullOrWhiteSpace(o.Text))) yield return $"An option of question '{question.Id}' lacks an id or a text.";
            foreach (var id in Repeated(question.Options.Select(o => o.Id))) yield return $"Question '{question.Id}' uses the option id '{id}' twice.";
            foreach (var text in Repeated(question.Options.Select(o => o.Text))) yield return $"Question '{question.Id}' offers \"{text}\" twice.";
        }
    }

    private static IEnumerable<string> Repeated(IEnumerable<string> values) => values.GroupBy(v => v).Where(g => g.Count() > 1).Select(g => g.Key);
}
