using PositiveRate.Grader;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>Captain is mastery flown flawlessly: all green, so a check passed with a note never makes one.</summary>
public class CaptainTests
{
    private static GradeResult Flawless(CheckStatus status) => new(
        "x", 1, ExerciseGrader.Version, "Standard", new Dictionary<string, double>(), Passed: true, Score: 100,
        new Integrity(true, []), [new TaskResult("t", TaskProgress.Complete, true, 100, 0, 10, [], [], [], [new CheckResult("c", "C", "", "", status, 100)])],
        Level: Strictness.TopLevel);

    private static readonly MarkSummary Unmarked = new(true, 0, new Dictionary<string, bool>());

    [Fact]
    public void A_flawless_top_level_pass_is_Captain_and_one_with_a_note_is_not()
    {
        Assert.True(Mastery.Captain(Flawless(CheckStatus.Pass), Unmarked));
        Assert.False(Mastery.Captain(Flawless(CheckStatus.Noted), Unmarked));
    }
}
