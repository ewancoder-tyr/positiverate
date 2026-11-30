using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// Precision practice on the ground: taxi patterns and braking, driven here by a made-up aircraft that goes exactly where it is told,
/// to show that every part can be completed and that its checks tell a good run from a poor one.
/// </summary>
public class GroundPracticeTests
{
    private const double KnotsToMs = 0.514444;

    /// <summary>An aircraft on flat ground that holds whatever speed and turn rate it is given.</summary>
    private sealed class Taxi
    {
        private double _t = 100, _east, _north, _heading = 90, _speedKt;

        public List<TelemetrySample> Samples { get; } = [];

        /// <param name="toKt">The speed it moves toward, by <paramref name="rateKtS"/> a second.</param>
        public Taxi Drive(double seconds, double toKt, double turnDegS = 0, double rateKtS = 100, double left = 0, double right = 0, double pedal = 0, double throttle = 0.25)
        {
            for (var i = 0; i < Math.Round(seconds * 10); i++)
            {
                _t += 0.1;
                _speedKt += Math.Clamp(toKt - _speedKt, -rateKtS * 0.1, rateKtS * 0.1);
                _heading = (_heading + turnDegS * 0.1 + 360) % 360;
                var (meters, radians) = (_speedKt * KnotsToMs * 0.1, _heading * Math.PI / 180);
                _east += meters * Math.Sin(radians);
                _north += meters * Math.Cos(radians);
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, LatitudeDeg = 40 + _north / 111_320, LongitudeDeg = -100 + _east / (111_320 * Math.Cos(40 * Math.PI / 180)),
                    HeadingDegMag = _heading, GroundSpeedKt = _speedKt, LeftBrakeRatio = left, RightBrakeRatio = right, RudderPedalRatio = pedal,
                    ThrottleRatio = throttle, PitchDeg = 0, BankDeg = 0, OnGround = true, Paused = false, SimRate = 1, AircraftIcao = "C172",
                });
            }

            return this;
        }

        public Taxi Stop(double seconds = 4) => Drive(seconds, 0, throttle: 0);
    }

    private static GradeResult Grade(string exercise, string part, Taxi taxi) =>
        ExerciseGrader.Grade(taxi.Samples, TestSyllabus.Part(exercise, part), Strictness.Standard);

    /// <summary>What kept a run from passing, for a failed assertion to show.</summary>
    private static string Why(GradeResult grade) =>
        string.Join("; ", grade.Integrity.Issues.Concat(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status == CheckStatus.Fail).Select(c => $"{c.Id}: {c.Actual}")));

    private static CheckResult Check(GradeResult grade, string id) => grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == id);

    private static double? PrecisionOf(string exercise, string part, GradeResult grade) => Precision.Of(TestSyllabus.Part(exercise, part), grade);

    /// <summary>A turn through 180° at 2 knots on a circle of this radius, each way, with a stop between.</summary>
    private static Taxi TurnAround(double radiusM)
    {
        var rate = 2 * KnotsToMs / radiusM * 180 / Math.PI;
        var seconds = 180 / rate + 0.5;
        return new Taxi().Stop().Drive(seconds, 2, -rate, left: 0.3, pedal: -1).Stop().Drive(seconds, 2, rate, right: 0.3, pedal: 1).Stop();
    }

    [Fact]
    public void A_turn_around_is_scored_on_the_space_it_took_and_the_tightest_the_aircraft_can_do_is_full_marks()
    {
        var tight = Grade("taxi-patterns", "pivot", TurnAround(3.25));

        Assert.True(tight.Passed, Why(tight));
        Assert.True(Check(tight, "left-space").Score > 98);
        Assert.True(Check(tight, "right-space").Score > 98);
        Assert.True(PrecisionOf("taxi-patterns", "pivot", tight) > 98);

        var medium = Grade("taxi-patterns", "pivot", TurnAround(5));
        Assert.True(medium.Passed, Why(medium));
        Assert.InRange(Check(medium, "left-space").Score!.Value, 71, 99);

        var wide = Grade("taxi-patterns", "pivot", TurnAround(9));
        Assert.False(wide.Passed);
        Assert.Equal(CheckStatus.Fail, Check(wide, "left-space").Status);
        Assert.StartsWith("18", Check(wide, "left-space").Actual, StringComparison.Ordinal);
    }

    [Fact]
    public void A_line_taxied_straight_passes_and_a_weaving_one_does_not()
    {
        var straight = Grade("taxi-patterns", "line", new Taxi().Stop().Drive(38, 10, rateKtS: 3).Stop());
        Assert.True(straight.Passed, Why(straight));
        Assert.Equal(100, Check(straight, "heading").Score);
        // No runway is near, so the distance from a centerline is unknown, and that never fails anything.
        Assert.Equal(CheckStatus.NotChecked, Check(straight, "centerline").Status);

        var weaving = new Taxi().Stop().Drive(7, 10, rateKtS: 3);
        for (var i = 0; i < 8; i++) weaving.Drive(2, 10, i % 2 == 0 ? 2 : -2);
        var grade = Grade("taxi-patterns", "line", weaving.Drive(20, 10).Stop());
        Assert.True(grade.Tasks[0].Status == TaskProgress.Complete);
        Assert.Equal(CheckStatus.Fail, Check(grade, "heading").Status);
    }

    [Fact]
    public void A_figure_eight_is_two_circles_that_each_close_where_they_began()
    {
        var round = Grade("taxi-patterns", "eight", new Taxi().Drive(4, 6).Drive(30, 6, -12).Drive(30, 6, 12).Drive(1, 6).Stop());

        Assert.True(round.Passed, Why(round));
        Assert.True(Check(round, "left-closed").Score > 85);
        Assert.True(Check(round, "right-closed").Score > 85);
        Assert.True(PrecisionOf("taxi-patterns", "eight", round) > 90);

        // Slowing half way round the left circle tightens nothing here, but it moves the place where the heading comes back round.
        var uneven = Grade("taxi-patterns", "eight", new Taxi().Drive(4, 6).Drive(15, 6, -12).Drive(15, 3, -12).Drive(30, 6, 12).Drive(1, 6).Stop());
        Assert.False(uneven.Passed);
        Assert.Equal(CheckStatus.Fail, Check(uneven, "left-closed").Status);
        Assert.Equal(CheckStatus.Fail, Check(uneven, "pace").Status);
    }

    [Fact]
    public void A_square_with_equal_sides_and_square_corners_closes()
    {
        // A corner is called once the side is 40 meters long, and the next side begins once that corner has been straight for a second.
        var taxi = new Taxi().Drive(3, 6);
        for (var side = 0; side < 4; side++) taxi.Drive(side == 0 ? 13.3 : 14, 6).Drive(6, 6, 15);
        var grade = Grade("taxi-patterns", "square", taxi.Drive(2, 6).Stop());

        Assert.True(grade.Passed, Why(grade));
        Assert.True(Check(grade, "closed").Score > 80);
        Assert.All(["side1", "side2", "side3", "side4"], id => Assert.True(Check(grade, id).Score > 90));
    }

    /// <summary>Up to speed, then braked to a stop at a rate, with each foot's pressure and a swing of the nose.</summary>
    private static Taxi BrakedStop(double fromKt, double lossKtS, double left, double right, double swingDegS = 0) =>
        new Taxi().Drive(fromKt / 3 + 2, fromKt + 1, rateKtS: 3, throttle: 0.6).Drive((fromKt + 1) / lossKtS, 0, swingDegS, lossKtS, left, right, throttle: 0).Stop();

    [Fact]
    public void A_gentle_stop_is_scored_on_staying_straight_on_even_brakes_and_on_how_gently_it_slowed()
    {
        var even = Grade("braking", "gentle", BrakedStop(20, 2, 0.3, 0.3));
        Assert.True(even.Passed, Why(even));
        Assert.Equal(100, Check(even, "straight").Score);
        Assert.Equal(100, Check(even, "even").Score);
        var best = PrecisionOf("braking", "gentle", even);

        var swerving = Grade("braking", "gentle", BrakedStop(20, 2, 0.6, 0.3, swingDegS: -1));
        Assert.False(swerving.Passed);
        Assert.Equal(CheckStatus.Fail, Check(swerving, "straight").Status);
        Assert.Equal("Up to 30% apart", Check(swerving, "even").Actual);
        Assert.True(PrecisionOf("braking", "gentle", swerving) < best);

        var harsh = Grade("braking", "gentle", BrakedStop(20, 6, 0.9, 0.9));
        Assert.Equal(CheckStatus.Fail, Check(harsh, "smooth").Status);
    }

    [Fact]
    public void A_firm_stop_is_timed_from_the_call_to_brake()
    {
        var firm = Grade("braking", "firm", BrakedStop(30, 6, 0.9, 0.9));
        Assert.True(firm.Passed, Why(firm));
        Assert.True(Check(firm, "prompt").Score > 95);

        var slow = Grade("braking", "firm", BrakedStop(30, 2, 0.3, 0.3));
        Assert.Equal(CheckStatus.Fail, Check(slow, "prompt").Status);

        // While the aircraft is still rolling the time is running, and nothing is said about it yet.
        var rolling = new Taxi().Drive(13, 31, rateKtS: 3, throttle: 0.6).Drive(2, 20, rateKtS: 6, left: 0.9, right: 0.9, throttle: 0);
        Assert.Equal(CheckStatus.NotChecked, Check(Grade("braking", "firm", rolling), "prompt").Status);
    }

    [Fact]
    public void One_brake_at_a_time_turns_the_aircraft_and_the_other_foot_must_stay_off()
    {
        Taxi Turns(double other) => new Taxi().Drive(4, 10).Drive(5, 10, -6, left: 0.2, right: other).Drive(2, 10).Drive(5, 10, 6, left: other, right: 0.2).Drive(1, 10).Stop();

        var clean = Grade("braking", "one-side", Turns(0));
        Assert.True(clean.Passed, Why(clean));
        Assert.Equal(100, PrecisionOf("braking", "one-side", clean));

        var both = Grade("braking", "one-side", Turns(0.15));
        Assert.False(both.Passed);
        Assert.Equal("Up to 15%", Check(both, "right-off").Actual);
    }

    [Fact]
    public void A_try_counts_toward_practice_only_when_the_part_was_flown_to_its_end_with_no_step_skipped()
    {
        var spec = TestSyllabus.Part("braking", "gentle");
        var unfinished = new Taxi().Drive(9, 21, rateKtS: 3, throttle: 0.6);
        Assert.Null(Precision.Of(spec, ExerciseGrader.Grade(unfinished.Samples, spec, Strictness.Standard)));

        var skipped = ExerciseGrader.Grade(new Taxi().Drive(3, 5).Stop(6).Samples, spec, Strictness.Standard, [new StepSkip("gentle", "roll", 102)]);
        Assert.Equal(TaskProgress.Complete, skipped.Tasks[0].Status);
        Assert.Null(Precision.Of(spec, skipped));
    }

    [Fact]
    public void Ground_distances_are_in_meters()
    {
        var latitude = TelemetryField.Get("latitudeDeg");
        var start = new TelemetrySample { SimTimeS = 0, LatitudeDeg = 40, LongitudeDeg = -100 };
        var north50 = new TelemetrySample { SimTimeS = 1, LatitudeDeg = 40 + 50.0 / 111_320, LongitudeDeg = -100 };
        var frame = new StepFrame(start, new Dictionary<string, TelemetrySample>());

        Assert.True(new AwayAtLeastCondition { Field = latitude, Value = 40 }.Holds(north50, frame));
        Assert.False(new AwayAtMostCondition { Field = latitude, Value = 40 }.Holds(north50, frame));
        Assert.Equal(50, new AwayAtMostCondition { Field = latitude, Value = 40 }.Progress(north50, frame, null).Actual!.Value, 0);
    }
}
