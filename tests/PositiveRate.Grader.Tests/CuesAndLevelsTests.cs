using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>The instructor names a missed target, each level of the mastery ladder tightens the limits, and a recording stands at the level every part was passed at.</summary>
public class CuesAndLevelsTests
{
    private static readonly ExerciseSpec Turns = TestSyllabus.Specs["level-turn"];

    /// <summary>A try at a part, at a level, passed or not, as the recording grader would have graded it.</summary>
    private static TryResult Try(int number, string partId, int level, bool passed, double score = 90) =>
        new(number, number * 100, number * 100 + 60, ExerciseGrader.Grade([], Turns.ForPart(partId), Strictness.Standard with { Level = level }) with { Passed = passed, Score = score }, [], partId);

    [Fact]
    public void A_missed_target_is_named_after_a_few_seconds_and_not_again_at_once()
    {
        var cues = new Cues();
        GoalStatus[] low = [new("altitudeFtMsl", "within", 100, null, -140, false), new("bankDeg", "near", -30, 5, -29, true)];

        Assert.Null(cues.Next(low, 0));
        Assert.Null(cues.Next(low, 2));
        Assert.Equal("Altitude. You are low.", cues.Next(low, 3));
        Assert.Null(cues.Next(low, 8));
        Assert.Equal("Altitude. You are low.", cues.Next(low, 15));
    }

    [Theory]
    [InlineData("bankDeg", "near", -30.0, -20.0, "Bank. Steepen it.")]
    [InlineData("bankDeg", "near", -30.0, -40.0, "Bank. Shallow it out.")]
    [InlineData("bankDeg", "absnear", 30.0, 38.0, "Bank. Shallow it out.")]
    [InlineData("airspeedKt", "within", 10.0, -12.0, "Airspeed. You are slow.")]
    [InlineData("verticalSpeedFpm", "abs<=", 200.0, 350.0, "You are climbing.")]
    [InlineData("slipDeg", "abs<=", 1.5, -2.0, "Ball. Step on the ball.")]
    public void A_cue_says_which_way_to_correct(string field, string op, double value, double actual, string line)
    {
        Assert.Equal(line, Cues.Line(new GoalStatus(field, op, value, 5, actual, false)));
        Assert.Contains(line, Cues.All);
    }

    [Fact]
    public void Each_level_of_the_ladder_tightens_every_limit()
    {
        var profile = new Strictness("Relaxed", new Dictionary<string, double> { ["altitude"] = 1.5 });

        Assert.Equal(1.5, profile.For("altitude"));
        Assert.Equal(1.2, (profile with { Level = 3 }).For("altitude"), 6);
        Assert.Equal(0.5, (profile with { Level = 5 }).For("attitude"));
    }

    [Fact]
    public void Each_try_is_graded_at_its_own_level()
    {
        var turn = Turns.Parts[1].Id;
        var grade = RecordingGrader.Grade([], Turns, Strictness.Standard with { Level = 4 }, null, [new TryStart(0, turn, 1), new TryStart(50, turn, 3)]);

        Assert.Equal([1, 3], grade.Tries!.Select(t => t.Grade.Level));
    }

    [Fact]
    public void A_recording_stands_at_the_lowest_level_its_parts_were_passed_at()
    {
        var ids = Turns.Parts.Select(p => p.Id).ToList();
        var allAtOne = ids.Select((id, i) => Try(i + 1, id, 1, true)).ToList();
        var oneLevelUp = allAtOne.Concat(ids.Skip(1).Select((id, i) => Try(ids.Count + i + 1, id, 2, true))).ToList();
        var allAtTwo = oneLevelUp.Append(Try(oneLevelUp.Count + 1, ids[0], 2, true)).ToList();

        Assert.Equal((true, 1), Standing(allAtOne));
        Assert.Equal((true, 1), Standing(oneLevelUp));
        Assert.Equal((true, 2), Standing(allAtTwo));

        // A failed try at a higher level takes nothing away from a pass below it.
        Assert.Equal((true, 2), Standing(allAtTwo.Append(Try(allAtTwo.Count + 1, ids[0], 3, false)).ToList()));

        static (bool, int) Standing(IReadOnlyList<TryResult> tries)
        {
            var grade = RecordingGrader.Combine(Turns, tries);
            return (grade.Passed, grade.Level);
        }
    }
}
