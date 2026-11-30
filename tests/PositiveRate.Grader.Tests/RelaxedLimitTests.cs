using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// A check can carry wider limits a miss still passes within, as a note: a check ride is not lost to one small miss,
/// and a check without them, such as the load factor, must always pass.
/// </summary>
public class RelaxedLimitTests
{
    private static ExerciseSpec Spec(string relaxed) => SyllabusJson.Read($$"""
        {
          "exerciseId": "test", "syllabusVersion": 1, "aircraft": "C172", "focus": [],
          "tasks": [{
            "id": "turn", "title": "Turn", "how": [], "notice": [],
            "checks": [{ "id": "bank", "type": "maxAbs", "label": "Bank", "field": "bankDeg", "limit": 35, "unit": "°"{{relaxed}} }],
            "guide": [{ "after": "start", "say": "Bank." }],
            "pattern": { "kind": "sequence", "steps": [
              { "id": "in", "text": "Bank", "conditions": [{ "field": "bankDeg", "op": ">=", "value": 20 }], "holdSeconds": 3 }
            ] }
          }]
        }
        """, "test");

    private static readonly ExerciseSpec Relaxed = Spec(""", "relaxed": { "limit": 40 }""");

    /// <summary>A turn held at this bank for five seconds.</summary>
    private static TaskResult Turn(ExerciseSpec spec, double bank, int level = 1) =>
        ExerciseGrader.Grade(
            [.. Enumerable.Range(0, 50).Select(i => new TelemetrySample { SimTimeS = 100 + i * 0.1, PitchDeg = 2, BankDeg = bank, AltitudeFtMsl = 3000, SimRate = 1 })],
            spec, Strictness.Standard with { Level = level }).Tasks[0];

    [Fact]
    public void A_miss_within_the_relaxed_limit_is_a_note_and_the_task_still_passes()
    {
        var task = Turn(Relaxed, 38);

        var bank = task.Checks.Single(c => c.Id == "bank");
        Assert.Equal(CheckStatus.Noted, bank.Status);
        Assert.Contains("with a note", bank.Expected, StringComparison.Ordinal);
        Assert.True(task.Passed);
        // The score is the miss's, so a pass with a note is never a perfect one.
        Assert.True(bank.Score < 70);
    }

    [Fact]
    public void Within_the_own_limit_it_passes_and_beyond_the_relaxed_one_it_fails()
    {
        Assert.Equal(CheckStatus.Pass, Turn(Relaxed, 30).Checks.Single(c => c.Id == "bank").Status);

        var beyond = Turn(Relaxed, 45);
        Assert.Equal(CheckStatus.Fail, beyond.Checks.Single(c => c.Id == "bank").Status);
        // A fail says the wider limits too, so the student sees how far it was from a note.
        Assert.Contains("with a note", beyond.Checks.Single(c => c.Id == "bank").Expected, StringComparison.Ordinal);
        Assert.False(beyond.Passed);
    }

    [Fact]
    public void A_check_without_relaxed_limits_fails_on_any_miss()
    {
        var task = Turn(Spec(""), 38);

        Assert.Equal(CheckStatus.Fail, task.Checks.Single(c => c.Id == "bank").Status);
        Assert.False(task.Passed);
    }

    [Fact]
    public void The_relaxed_limit_tightens_with_the_level_as_the_own_one_does()
    {
        // At level 3 both limits are 20% tighter: 28° and 32°.
        Assert.Equal(CheckStatus.Noted, Turn(Relaxed, 30, level: 3).Checks.Single(c => c.Id == "bank").Status);
        Assert.Equal(CheckStatus.Fail, Turn(Relaxed, 38, level: 3).Checks.Single(c => c.Id == "bank").Status);
    }

    [Theory]
    [InlineData(""", "relaxed": { "limmit": 40 }""", "relaxed limits it can't take")]
    [InlineData(""", "relaxed": {}""", "change nothing")]
    [InlineData(""", "info": true, "relaxed": { "limit": 40 }""", "no limit to relax")]
    public void Relaxed_limits_the_check_cannot_take_are_refused(string relaxed, string reason)
    {
        var refusal = Assert.Throws<InvalidDataException>(() => Spec(relaxed)).Message;

        Assert.Contains(reason, refusal, StringComparison.Ordinal);
    }
}
