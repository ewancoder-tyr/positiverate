using System.Text.Json;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>Flies a few exercises on synthetic telemetry, to prove the specs measure what they claim.</summary>
public class LoadFactorAndRadioExerciseTests
{
    private static ExerciseSpec Load(string name) => TestSyllabus.Specs[name];

    private static TelemetrySample At(double t, double bank = 0, double g = 1, double speed = 95, double yaw = 0, double vs = 0) => new()
    {
        SimTimeS = t, PitchDeg = 3, BankDeg = bank, LoadFactorG = g, AirspeedKt = speed, YawRateDegS = yaw, VerticalSpeedFpm = vs, AltitudeFtMsl = 4000,
        HeadingDegTrue = 90, ThrottleRatio = 0.7, SlipDeg = 0, OnGround = false, Paused = false, SimRate = 1,
    };

    private static IEnumerable<TelemetrySample> Hold(double from, double seconds, double bank = 0, double g = 1, double speed = 95, double yaw = 0) =>
        Enumerable.Range(0, (int)(seconds * 10)).Select(i => At(from + i * 0.1, bank, g, speed, yaw));

    /// <summary>Level, a landmark picked for 10 s, then a full circle at 45°, rolled out about 20° before the landmark, at 95 KIAS (about 11.5°/s at 45°).</summary>
    private static List<TelemetrySample> SteepTurn(int sign, double g, double rolloutLate = 0)
    {
        var flight = Hold(98, 22).Select(s => s with { HeadingDegMag = 90 }).ToList();
        double t = 120, heading = 90, bank = 0, turned = 0;
        var rollingOut = false;
        while (true)
        {
            if (!rollingOut && turned >= 340 + rolloutLate) rollingOut = true;
            bank = rollingOut ? Math.Max(0, bank - 1.5) : Math.Min(45, bank + 1.5);
            var rate = 11.5 * Math.Tan(bank * Math.PI / 180);
            turned += rate * 0.1;
            heading = ((heading + sign * rate * 0.1) % 360 + 360) % 360;
            flight.Add(At(t, sign * bank, bank >= 40 ? g : 1) with { HeadingDegMag = heading });
            t += 0.1;
            if (rollingOut && bank == 0) break;
        }

        flight.AddRange(Hold(t, 8).Select(s => s with { HeadingDegMag = heading }));
        return TestSyllabus.HeldThroughPause(flight, 108);
    }

    private static GradeResult SteepTurnGrade(string part, double g, double rolloutLate = 0) =>
        ExerciseGrader.Grade(SteepTurn(part == "left" ? -1 : 1, g, rolloutLate), Load("adv-steep-turn").ForPart(part), Strictness.Standard);

    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public void A_good_steep_turn_passes_each_way_as_a_part_of_its_own(string part)
    {
        var grade = SteepTurnGrade(part, 1.41);

        Assert.True(grade.Passed, JsonSerializer.Serialize(grade));
    }

    [Fact]
    public void A_steep_turn_at_the_wrong_load_factor_fails_that_check()
    {
        var grade = SteepTurnGrade("right", 1.0);

        Assert.Equal(CheckStatus.Fail, grade.Tasks[^1].Checks.Single(c => c.Id == "g").Status);
    }

    [Fact]
    public void A_steep_turn_rolled_out_well_past_the_landmark_fails_the_rollout()
    {
        var grade = SteepTurnGrade("left", 1.41, rolloutLate: 30);

        Assert.Equal(CheckStatus.Fail, grade.Tasks[^1].Checks.Single(c => c.Id == "rollout").Status);
    }

    [Fact]
    public void G_awareness_needs_the_load_factor_for_each_bank()
    {
        List<TelemetrySample> flight =
        [
            .. Hold(100, 22), .. Hold(122, 7, 30, 1.15), .. Hold(129, 7, 45, 1.41), .. Hold(136, 7, 60, 2.0), .. Hold(143, 5),
        ];

        var grade = ExerciseGrader.Grade(TestSyllabus.HeldThroughPause(flight, 122), Load("adv-g-awareness"), Strictness.Standard);

        Assert.True(grade.Passed, JsonSerializer.Serialize(grade));
    }

    [Fact]
    public void Standard_rate_is_a_measured_step()
    {
        List<TelemetrySample> flight = [.. Hold(100, 22), .. Hold(122, 32, 15, 1.04, 95, 3), .. Hold(154, 5)];

        Assert.Contains("rate", ExerciseGrader.Grade(TestSyllabus.HeldThroughPause(flight, 122), Load("adv-standard-rate"), Strictness.Standard).Tasks[^1].Milestones);

        List<TelemetrySample> tooFast = [.. Hold(100, 22), .. Hold(122, 32, 25, 1.1, 95, 6), .. Hold(154, 5)];

        Assert.DoesNotContain("rate", ExerciseGrader.Grade(TestSyllabus.HeldThroughPause(tooFast, 122), Load("adv-standard-rate"), Strictness.Standard).Tasks[^1].Milestones);
    }

    [Fact]
    public void Lost_comms_will_not_move_on_until_the_code_is_set()
    {
        var wrong = Hold(100, 5).Select(s => s with { TransponderCode = 1200 }).ToList();
        var right = Hold(100, 5).Select(s => s with { TransponderCode = 7600 }).ToList();

        Assert.DoesNotContain("code", ExerciseGrader.Grade(wrong, TestSyllabus.Advanced.Specs["adv-lost-comms"], Strictness.Standard).Tasks[0].Milestones);
        Assert.Contains("code", ExerciseGrader.Grade(right, TestSyllabus.Advanced.Specs["adv-lost-comms"], Strictness.Standard).Tasks[0].Milestones);
    }
}
