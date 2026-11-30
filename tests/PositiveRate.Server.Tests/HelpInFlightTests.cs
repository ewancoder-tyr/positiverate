using System.Net.Http.Json;
using System.Text.Json;
using PositiveRate.Grader;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>
/// Help in flight: the instructor's cues and the targets on screen. An unaided exercise, the first solo, starts without it and the student may turn it on;
/// the top level of the mastery ladder never has it. Grading is the same either way.
/// </summary>
public class HelpInFlightTests
{
    private static async Task<bool> HelpAsync(TestSchool school) =>
        (await school.LiveAsync()).GetProperty("attempt").GetProperty("help").GetBoolean();

    [Fact]
    public void Only_the_first_solo_is_flown_without_help_from_the_start()
    {
        var unaided = TestSchool.Course.All.Where(e => e.Unaided).Select(e => e.ExerciseId);

        Assert.Equal(["solo-check"], unaided);
    }

    [Fact]
    public async Task An_unaided_exercise_starts_without_help_and_the_student_can_turn_it_on_and_off()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));

        var id = await school.StartAsync("solo-check");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 2));
        Assert.False(await HelpAsync(school));

        (await school.Http.PostAsJsonAsync($"/api/attempts/{id}/help", new { enabled = true })).EnsureSuccessStatusCode();
        Assert.True(await HelpAsync(school));

        (await school.Http.PostAsJsonAsync($"/api/attempts/{id}/help", new { enabled = false })).EnsureSuccessStatusCode();
        Assert.False(await HelpAsync(school));
    }

    [Fact]
    public async Task Any_other_exercise_starts_with_help()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(100, 1));

        await school.StartAsync("straight-level");
        await school.FlyAsync(socket, TestSchool.LevelFlight(101, 2));

        Assert.True(await HelpAsync(school));
    }

    [Fact]
    public void The_top_level_is_flown_without_help_and_it_cannot_be_turned_on()
    {
        var spec = TestSchool.Course.Find("straight-level")!;
        var attempt = new Attempt
        {
            Id = "a", UserId = "u", FlightId = "f", CourseId = TestSchool.CourseId, ExerciseId = spec.ExerciseId,
            StartSimS = 0, StartedAt = DateTimeOffset.UnixEpoch, Status = AttemptStatus.Recording,
        };
        var active = new ActiveAttempt(attempt, spec, Strictness.Standard with { Level = Strictness.TopLevel }, autoEnd: false, cues: true);

        Assert.False(active.Live(0).Help);
        Assert.Throws<ConflictException>(() => active.SetHelp(true));
        active.SetHelp(false);
    }
}
