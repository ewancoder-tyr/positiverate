using PositiveRate.Grader;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>What a failed try is said to have missed, read while the next try is flown.</summary>
public class MissesTests
{
    private static readonly ExerciseSpec Level = TestSchool.Course.Find("straight-level")!;

    private static GradeResult Grade(bool passed, Integrity integrity, params CheckResult[] checks) =>
        new("straight-level", 1, "test", "standard", new Dictionary<string, double>(), passed, 40, integrity,
            [new TaskResult("main", TaskProgress.Complete, passed, 40, 0, 60, [], [], [], checks)]);

    private static readonly Integrity Valid = new(true, []);

    [Fact]
    public void A_failed_try_names_each_failed_item_with_its_task_standard_and_what_was_recorded()
    {
        var grade = Grade(false, Valid,
            new CheckResult("alt", "Altitude", "±100 ft", "160 ft off", CheckStatus.Fail, 20),
            new CheckResult("hdg", "Heading", "±10°", "4° off", CheckStatus.Pass, 100),
            new CheckResult("skip", "Trim", "Done", "Skipped by you", CheckStatus.NotChecked, null));

        var missed = Assert.Single(Misses.Of(Level, grade));
        Assert.Equal(new Missed(Level.Tasks.First(t => t.Id == "main").Title, "Altitude", "±100 ft", "160 ft off"), missed);
    }

    [Fact]
    public void A_passed_try_misses_nothing_and_a_broken_recording_says_why()
    {
        Assert.Empty(Misses.Of(Level, Grade(true, Valid, new CheckResult("alt", "Altitude", "±100 ft", "20 ft off", CheckStatus.Pass, 100))));
        var broken = Misses.Of(Level, Grade(false, new Integrity(false, ["The sim was paused"])));
        Assert.Equal([new Missed("Recording", "The sim was paused")], broken);
    }
}
