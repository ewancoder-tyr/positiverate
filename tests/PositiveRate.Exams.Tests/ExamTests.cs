using System.Text;
using Xunit;

namespace PositiveRate.Exams.Tests;

public class ExamTests
{
    private static ExamQuestion One(string id, string? topic = null) =>
        new(id, $"Question {id}?", [new("a", "Right", true), new("b", "Wrong"), new("c", "Also wrong")], topic, "Because.");

    private static readonly ExamQuestion Several =
        new("several", "Which two?", [new("a", "Yes", true), new("b", "Yes too", true), new("c", "No")], "Pairs");

    private static readonly Exam Exam = new("test", "Test", 3, 75, [One("q1", "Singles"), One("q2", "Singles"), One("q3"), Several]);

    private static ExamAnswers Answers(params (string Question, string[] Chosen)[] chosen) =>
        new(Exam.Version, chosen.ToDictionary(c => c.Question, c => (IReadOnlyList<string>)c.Chosen));

    [Fact]
    public void A_paper_shows_every_question_and_never_which_option_is_correct()
    {
        var paper = ExamPaper.Of(Exam);

        Assert.Equal(["q1", "q2", "q3", "several"], paper.Questions.Select(q => q.Id));
        Assert.Equal([false, false, false, true], paper.Questions.Select(q => q.Multiple));
        Assert.Equal(["a", "b", "c"], paper.Questions[0].Options.Select(o => o.Id));
        Assert.DoesNotContain(typeof(PaperOption).GetProperties(), p => p.Name == nameof(ExamOption.Correct));
        Assert.DoesNotContain(typeof(PaperQuestion).GetProperties(), p => p.Name == nameof(ExamQuestion.Why));
    }

    [Fact]
    public void Three_of_four_passes_at_75_percent_and_two_of_four_does_not()
    {
        var passed = ExamGrader.Grade(Exam, Answers(("q1", ["a"]), ("q2", ["a"]), ("q3", ["b"]), ("several", ["a", "b"])));
        var failed = ExamGrader.Grade(Exam, Answers(("q1", ["a"]), ("q2", ["b"]), ("q3", ["b"]), ("several", ["b", "a"])));

        Assert.True(passed is { Correct: 3, Total: 4, Percent: 75, Passed: true });
        Assert.True(failed is { Correct: 2, Percent: 50, Passed: false });
        Assert.Equal([new TopicResult("Singles", 1, 2), new TopicResult("Pairs", 1, 1)], failed.Topics);
    }

    [Fact]
    public void A_question_with_several_correct_options_needs_exactly_those()
    {
        bool Right(params string[] chosen) => ExamGrader.Grade(Exam, Answers(("several", chosen))).Questions[3].Correct;

        Assert.True(Right("a", "b"));
        Assert.False(Right("a"));
        Assert.False(Right("a", "b", "c"));
        Assert.False(Right());
    }

    [Fact]
    public void A_question_left_out_is_wrong_and_says_it_was_not_answered()
    {
        var result = ExamGrader.Grade(Exam, Answers(("q1", ["a"])));

        Assert.True(result.Questions[0] is { Answered: true, Correct: true });
        Assert.True(result.Questions[1] is { Answered: false, Correct: false });
    }

    [Fact]
    public void A_result_can_be_read_without_the_exam()
    {
        var question = ExamGrader.Grade(Exam, Answers(("q1", ["b"]))).Questions[0];

        Assert.Equal("Question q1?", question.Text);
        Assert.Equal("Because.", question.Why);
        Assert.Equal([new OptionResult("a", "Right", true, false), new OptionResult("b", "Wrong", false, true), new OptionResult("c", "Also wrong", false, false)], question.Options);
    }

    [Fact]
    public void The_percent_shown_is_rounded_down_and_the_pass_never_hangs_on_rounding()
    {
        Assert.False(ExamGrader.Passes(2, 3, 67));
        Assert.True(ExamGrader.Passes(2, 3, 66));
        Assert.Equal(66, ExamGrader.Grade(Exam with { Questions = [One("q1"), One("q2"), One("q3")] }, Answers(("q1", ["a"]), ("q2", ["a"]))).Percent);
    }

    [Fact]
    public void Answers_that_do_not_belong_to_the_exam_are_refused()
    {
        string Refusal(ExamAnswers answers) => Assert.Throws<ExamAnswersException>(() => ExamGrader.Grade(Exam, answers)).Message;

        Assert.Contains("has changed", Refusal(Answers() with { Version = 2 }), StringComparison.Ordinal);
        Assert.Contains("no question 'q9'", Refusal(Answers(("q9", ["a"]))), StringComparison.Ordinal);
        Assert.Contains("no option 'z'", Refusal(Answers(("q1", ["z"]))), StringComparison.Ordinal);
        Assert.Contains("takes one answer", Refusal(Answers(("q1", ["a", "b"]))), StringComparison.Ordinal);
    }

    [Fact]
    public void A_faulty_exam_is_named_problem_by_problem()
    {
        var faulty = new Exam("x", "X", 0, 120,
        [
            new("q", "No right answer?", [new("a", "One"), new("b", "Two")]),
            new("q", "One option?", [new("a", "Only", true)]),
            new("all", "All right?", [new("a", "Same", true), new("a", "Same", true)]),
        ]);

        var problems = string.Join(" ", ExamValidator.Problems(faulty));

        foreach (var expected in new[] { "version", "pass mark", "'q' is used twice", "no correct option", "at least two options", "asks nothing", "option id 'a' twice", "\"Same\" twice" })
            Assert.Contains(expected, problems, StringComparison.Ordinal);
        Assert.Empty(ExamValidator.Problems(Exam));
        Assert.Contains("no questions", string.Join(" ", ExamValidator.Problems(Exam with { Questions = [] })), StringComparison.Ordinal);
    }

    [Fact]
    public void An_exam_is_read_strictly_from_json()
    {
        static Exam Read(string json) => ExamJson.Read(new MemoryStream(Encoding.UTF8.GetBytes(json)), "test.json");
        const string Good = """{"id":"e","title":"E","version":1,"passPercent":80,"questions":[{"id":"q","text":"Q?","options":[{"id":"a","text":"A","correct":true},{"id":"b","text":"B"}]}]}""";

        Assert.Equal("Q?", Read(Good).Questions[0].Text);
        Assert.StartsWith("test.json", Assert.Throws<InvalidDataException>(() => Read(Good.Replace("passPercent", "passPercnt", StringComparison.Ordinal))).Message, StringComparison.Ordinal);
        Assert.Contains("no correct option", Assert.Throws<InvalidDataException>(() => Read(Good.Replace(",\"correct\":true", "", StringComparison.Ordinal))).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Time_kept_per_question_is_recorded_with_the_result_and_changes_no_grade()
    {
        var timed = Answers(("q1", ["a"])) with { Seconds = new Dictionary<string, double> { ["q1"] = 12.5, ["q2"] = -3, ["gone"] = 99 } };

        var result = ExamGrader.Grade(Exam, timed);

        Assert.Equal([12.5, 0, null, null], result.Questions.Select(q => q.Seconds));
        Assert.Equal(12.5, result.Seconds);
        Assert.Null(ExamGrader.Grade(Exam, Answers(("q1", ["a"]))).Seconds);
        Assert.Equal(ExamGrader.Grade(Exam, Answers(("q1", ["a"]))).Correct, result.Correct);
    }
}
