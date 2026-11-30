using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Grader.Tests;

/// <summary>
/// Every part of the four lessons that follow Navigraph's lesson 4 (power, climbs, cruise descents, the glide),
/// flown by a made-up aircraft that does exactly what each step asks: each part must be passable as written.
/// </summary>
public class ClimbsAndDescentsTests
{
    /// <summary>A flight put together from stretches, each a steady state held for some seconds.</summary>
    private sealed class Flight
    {
        public List<TelemetrySample> Samples { get; } = [];
        private double _t = 100;
        private double _altitude = 5000;

        public Flight Fly(double seconds, double ias, double vs = 0, double bank = 0, double throttle = 0.7, double rpm = 2300, double slip = 0, double pitch = 2)
        {
            for (var i = 0; i < (int)(seconds * 10); i++)
            {
                _t += 0.1;
                _altitude += vs / 600;
                Samples.Add(new TelemetrySample
                {
                    SimTimeS = _t, PitchDeg = pitch, BankDeg = bank, VerticalSpeedFpm = vs, AirspeedKt = ias, AltitudeFtMsl = _altitude, HeadingDegTrue = 90,
                    ThrottleRatio = throttle, EngineRpm = rpm, SlipDeg = slip, OnGround = false, Paused = false, SimRate = 1,
                });
            }
            return this;
        }

        public Flight Level() => Fly(17, 100);
        public Flight Climb(double seconds, double bank = 0, double ias = 75, double slip = 0) => Fly(seconds, ias, 500, bank, throttle: 1, rpm: 2500, slip: slip, pitch: 8);
        public Flight Descent(double seconds, double bank = 0, double ias = 100) => Fly(seconds, ias, -500, bank, throttle: 0.4, rpm: 1800, pitch: -1);
        public Flight Glide(double seconds, double bank = 0, double ias = 68) => Fly(seconds, ias, -700, bank, throttle: 0, rpm: 1100, pitch: 0);
    }

    private static GradeResult Grade(string exercise, string part, Flight flight) =>
        ExerciseGrader.Grade(flight.Samples, TestSyllabus.Part(exercise, part), Strictness.Standard);

    private static string Why(GradeResult grade) => string.Join("; ",
        grade.Tasks.Where(t => t.Current is not null).Select(t => $"{t.TaskId} waits at {t.Current!.StepId}")
            .Concat(grade.Tasks.SelectMany(t => t.Checks).Where(c => c.Status == CheckStatus.Fail).Select(c => $"{c.Id}: {c.Actual}")));

    private static void Passes(string exercise, string part, Flight flight)
    {
        var grade = Grade(exercise, part, flight);
        Assert.True(grade.Passed, Why(grade));
    }

    [Fact]
    public void Rudder_with_power_passes_with_the_ball_centered_at_each_setting()
    {
        var flight = new Flight().Level().Fly(10, 108, throttle: 1, rpm: 2600).Fly(10, 95, throttle: 0.2, rpm: 1500).Fly(10, 105, throttle: 1, rpm: 2600).Fly(8, 105);
        Passes("power", "rudder", flight);
    }

    [Fact]
    public void Rudder_with_power_fails_when_the_ball_is_left_out_at_full_power()
    {
        var flight = new Flight().Level().Fly(10, 108, throttle: 1, rpm: 2600, slip: 2.5).Fly(10, 95, throttle: 0.2, rpm: 1500).Fly(10, 105, throttle: 1, rpm: 2600).Fly(8, 105);
        var grade = Grade("power", "rudder", flight);
        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, grade.Tasks.SelectMany(t => t.Checks).Single(c => c.Id == "ball").Status);
    }

    [Fact]
    public void The_turns_in_the_climb_are_left_then_right_at_twenty_degrees()
    {
        var flight = new Flight().Climb(16).Climb(7).Climb(20, bank: -20).Climb(5).Climb(8).Climb(7).Climb(20, bank: 20).Climb(5);
        Passes("climb", "turns", flight);
    }

    [Fact]
    public void A_climbing_turn_to_the_wrong_side_is_not_taken_for_the_one_called()
    {
        var flight = new Flight().Climb(16).Climb(7).Climb(30, bank: 20);
        var grade = Grade("climb", "turns", flight);
        Assert.Equal("turn", grade.Tasks.Single(t => t.TaskId == "turn-left").Current!.StepId);
    }

    [Fact]
    public void A_climbing_turn_that_loses_the_airspeed_fails_the_airspeed()
    {
        var flight = new Flight().Climb(16).Climb(7).Climb(20, bank: -20, ias: 68).Climb(5).Climb(8).Climb(7).Climb(20, bank: 20).Climb(5);
        var grade = Grade("climb", "turns", flight);
        Assert.False(grade.Passed);
        Assert.Equal(CheckStatus.Fail, grade.Tasks.Single(t => t.TaskId == "turn-left").Checks.Single(c => c.Id == "speed").Status);
    }

    [Fact]
    public void The_level_off_from_the_climb_begins_in_the_climb()
    {
        var flight = new Flight().Climb(16).Fly(5, 80, throttle: 1, rpm: 2600).Fly(4, 95, throttle: 1, rpm: 2600).Fly(6, 100);
        Passes("climb", "level-off", flight);
    }

    [Fact]
    public void The_cruise_descent_and_its_turns_and_level_off_pass()
    {
        Passes("power-on-descent", "descent", new Flight().Level().Descent(30));
        Passes("power-on-descent", "turns", new Flight().Descent(16).Descent(7).Descent(17, bank: -30).Descent(5).Descent(8).Descent(7).Descent(17, bank: 30).Descent(5));
        Passes("power-on-descent", "level-off", new Flight().Descent(16).Fly(8, 100));
    }

    [Fact]
    public void Pitch_and_power_are_each_changed_alone_in_the_descent()
    {
        var flight = new Flight().Descent(8)
            .Fly(5, 108, -800, throttle: 0.4, rpm: 1800, pitch: -4).Fly(5, 100, -500, throttle: 0.4, rpm: 1800, pitch: -1)
            .Fly(5, 100, -800, throttle: 0.3, rpm: 1600, pitch: -1).Fly(5, 100, -500, throttle: 0.4, rpm: 1800, pitch: -1)
            .Fly(6, 100);
        Passes("power-on-descent", "pitch-power", flight);
    }

    [Fact]
    public void The_glide_and_its_turns_and_exit_pass()
    {
        Passes("power-off-descent", "glide", new Flight().Level().Glide(4, ias: 85).Glide(30));
        Passes("power-off-descent", "turns", new Flight().Glide(16).Glide(7).Glide(17, bank: -30).Glide(5).Glide(8).Glide(7).Glide(17, bank: 30).Glide(5));
        Passes("power-off-descent", "level-off", new Flight().Glide(16).Fly(3, 75, throttle: 1, rpm: 2500).Fly(6, 95));
    }

    [Fact]
    public void The_climbs_at_vy_and_vx_pass_once_settled()
    {
        Passes("climb", "vy", new Flight().Level().Climb(3, ias: 90).Climb(40));
        Passes("climb", "vx", new Flight().Climb(5).Climb(30, ias: 65));
    }

    [Fact]
    public void The_clearing_turns_are_a_part_of_the_climb_and_must_keep_climbing()
    {
        Passes("climb", "clearing", new Flight().Climb(20).Climb(12, bank: -15).Climb(12, bank: 15).Climb(30));

        var sinking = new Flight().Climb(20).Fly(12, 75, -100, bank: -15, throttle: 1, rpm: 2500).Climb(12, bank: 15).Climb(30);
        Assert.False(Grade("climb", "clearing", sinking).Passed);
    }
}
