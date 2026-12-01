using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using PositiveRate.Grader;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Server.Tests;

/// <summary>
/// The two ways the school changes the sim besides placing the aircraft: the weather, set only when the student asks,
/// and failures of the aircraft's systems, which happen only in a recording of an exercise that names them.
/// </summary>
public class WeatherAndFailuresTests
{
    private static readonly CoursePackage Syllabus = TestSchool.Course;

    [Fact]
    public async Task Setting_the_weather_asks_the_connector_for_the_exercises_weather_and_shows_its_answer()
    {
        await using var school = await TestSchool.StartAsync(extraDir: TestSchool.DraftsDir);
        var socket = await school.ConnectAsync();
        Assert.IsType<WelcomeMessage>(await TestSchool.ReceiveAsync(socket));
        await school.FlyAsync(socket, TestSchool.LevelFlight(0, 1));

        // An exercise that names no weather gets a clear sky, calm wind, and smooth air.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/positive-rate-ppl/exercises/straight-level/weather", null)).StatusCode);
        Assert.Equal(new SetWeatherMessage(), Assert.IsType<SetWeatherMessage>(await TestSchool.ReceiveAsync(socket)));

        await TestSchool.SendAsync(socket, new WeatherResultMessage(true, "Weather set: clear sky."));
        await TestSchool.UntilAsync(async () => (await school.LiveAsync()).TryGetProperty("weather", out _));
        Assert.Equal("Weather set: clear sky.", (await school.LiveAsync()).GetProperty("weather").GetProperty("note").GetString());

        // The exercise flown in rough air asks for rough air, and still for nothing about the aircraft.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/positive-rate-ppl/exercises/adv-turbulence/weather", null)).StatusCode);
        Assert.True(Assert.IsType<SetWeatherMessage>(await TestSchool.ReceiveAsync(socket)).Turbulence > 0);

        // An exercise of another course that needs a wind asks for that wind: the weather belongs to the exercise, whichever course it is in.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/courses/{TestSchool.AdvancedCourseId}/exercises/adv-s-turns/weather", null)).StatusCode);
        Assert.Equal((10, 360), Assert.IsType<SetWeatherMessage>(await TestSchool.ReceiveAsync(socket)) is var wind ? ((int)wind.WindKt, (int)wind.WindFromDeg) : default);

        // An exercise flown by the instruments asks for cloud around the aircraft, in calm and smooth air.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"/api/courses/{TestSchool.InstrumentCourseId}/exercises/instrument-turns/weather", null)).StatusCode);
        Assert.Equal(new SetWeatherMessage(Cloud: true), Assert.IsType<SetWeatherMessage>(await TestSchool.ReceiveAsync(socket)));
    }

    /// <summary>
    /// The third way: a new flight in the sim at the place a lesson names, cold and dark. Only such a lesson offers it, only on the
    /// student's confirmed word, and a recording in progress ends first, as the flight it was made on is about to be gone.
    /// </summary>
    [Fact]
    public async Task A_new_flight_at_a_lessons_own_place_is_asked_for_only_where_a_lesson_names_one_and_only_when_confirmed()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        Assert.IsType<WelcomeMessage>(await TestSchool.ReceiveAsync(socket));
        await school.FlyAsync(socket, TestSchool.LevelFlight(0, 1));
        var navigation = $"/api/courses/{TestSchool.NavigationCourseId}/exercises";
        var place = TestSchool.Navigation.Find("engine-start")!.StartPlace!;

        // A lesson that names no place has nothing to ask for, confirmed or not.
        Assert.Null(Syllabus.Find("straight-level")!.StartPlace);
        Assert.Equal(HttpStatusCode.NotFound, (await school.Http.PostAsJsonAsync("/api/courses/positive-rate-ppl/exercises/straight-level/start-place", new { confirmed = true })).StatusCode);
        Assert.Null(TestSchool.Navigation.Find("taxi-out")!.StartPlace);

        // Without the student's word nothing is sent to the sim.
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.PostAsJsonAsync($"{navigation}/engine-start/start-place", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await school.Http.PostAsJsonAsync($"{navigation}/engine-start/start-place", new { confirmed = false })).StatusCode);

        var recording = await school.StartAsync("straight-level");
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsJsonAsync($"{navigation}/engine-start/start-place", new { confirmed = true })).StatusCode);
        Assert.Equal(new StartFlightMessage(place.LatitudeDeg, place.LongitudeDeg, place.HeadingDegTrue), Assert.IsType<StartFlightMessage>(await TestSchool.ReceiveAsync(socket)));
        Assert.False((await school.LiveAsync()).TryGetProperty("attempt", out _));
        Assert.NotEqual("recording", (await school.Http.GetFromJsonAsync<JsonElement>($"/api/attempts/{recording}")).GetProperty("status").GetString());

        await TestSchool.SendAsync(socket, new StartFlightResultMessage(true, "A new flight was started."));
        await TestSchool.UntilAsync(async () => (await school.LiveAsync()).TryGetProperty("startFlight", out _));
        Assert.Equal("A new flight was started.", (await school.LiveAsync()).GetProperty("startFlight").GetProperty("note").GetString());
    }

    [Fact]
    public async Task The_weather_can_be_set_while_a_recording_runs_and_the_recording_carries_on()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        await school.FlyAsync(socket, TestSchool.LevelFlight(0, 1));
        var id = await school.StartAsync("straight-level");

        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync("/api/courses/positive-rate-ppl/exercises/straight-level/weather", null)).StatusCode);

        Assert.Equal(id, (await school.LiveAsync()).GetProperty("attempt").GetProperty("id").GetString());
    }

    /// <summary>Straight and level flight with the engine failing two seconds into the measured hold, graded from the first step.</summary>
    private static ExerciseSpec EngineFailsInTheHold()
    {
        var level = Syllabus.Find("straight-level")!;
        var failure = new FailureSpec { Systems = [SimSystem.Engine], Step = "hold", AfterSeconds = 2 };
        return level with
        {
            Tasks = [.. level.Tasks.Select(t => t.Id == "main" ? t with { Failures = [failure] } : t)],
        };
    }

    private static ActiveAttempt Recording(ExerciseSpec spec) =>
        new(new Attempt { Id = "a", UserId = "u", FlightId = "f", CourseId = "c", ExerciseId = spec.ExerciseId, StartSimS = 0, StartedAt = DateTimeOffset.UnixEpoch, Status = AttemptStatus.Recording },
            spec, Strictness.Standard, autoEnd: false);

    [Fact]
    public void A_failure_comes_once_during_its_step_and_not_before()
    {
        var spec = EngineFailsInTheHold();
        Assert.True(spec.FailsSystems);
        Assert.Empty(SpecValidator.Problems(spec));
        var recording = Recording(spec);

        var failed = new List<(double T, SimSystem System)>();
        string? stepWhenFailed = null;
        foreach (var sample in TestSchool.LevelFlight(0, 60))
        {
            recording.Follow(sample);
            foreach (var system in recording.FailuresDue())
            {
                failed.Add((sample.SimTimeS, system));
                stepWhenFailed = recording.Live(sample.SimTimeS).Grade!.Tasks.Single(t => t.TaskId == "main").Current?.StepId;
            }
        }

        var (at, what) = Assert.Single(failed);
        Assert.Equal(SimSystem.Engine, what);
        Assert.Equal("hold", stepWhenFailed);
        // The shared opening takes ten seconds of level flight first: the failure belongs to the step after it.
        Assert.InRange(at, 12, 20);
    }

    [Fact]
    public void An_exercise_without_failures_never_fails_anything()
    {
        var recording = Recording(Syllabus.Find("straight-level")!);
        foreach (var sample in TestSchool.LevelFlight(0, 60))
        {
            recording.Follow(sample);
            Assert.Empty(recording.FailuresDue());
        }
    }

    [Fact]
    public void Only_the_engine_failure_after_takeoff_fails_a_system()
    {
        // Its lesson page asks for the student's agreement: see the lesson start component.
        // The lesson is in C172 PPL: Extreme conditions, with landing ahead and the turn back as its two parts; no other course fails anything.
        var failing = Assert.Single(TestSchool.Extreme.All, s => s.FailsSystems);
        Assert.Equal("engine-failure", failing.ExerciseId);
        Assert.Equal(["land-ahead", "turn-back"], failing.Parts.Where(p => failing.ForPart(p.Id).FailsSystems).Select(p => p.Id));
        Assert.All(failing.Tasks, task => Assert.Equal([SimSystem.Engine], task.Failures.SelectMany(f => f.Systems)));
        Assert.DoesNotContain(Syllabus.All.Concat(TestSchool.Advanced.All), s => s.FailsSystems);
    }

    /// <summary>A takeoff and a climb at 75 kts straight ahead, on the ground until 20 s and then 12 ft a second, as a connector would send it.</summary>
    private static IEnumerable<TelemetrySample> ClimbOut(double from, double to, bool engineFailed = false) =>
        Enumerable.Range((int)(from * 10) + 1, (int)((to - from) * 10)).Select(i => i / 10.0).Select(t => new TelemetrySample
        {
            SimTimeS = t, WallTimeMs = 1_700_000_000_000 + (long)(t * 1000), OnGround = t < 20, AirspeedKt = t < 20 ? t * 3 : 75, GroundSpeedKt = t < 20 ? t * 3 : 75,
            HeightFtAgl = Math.Max(0, (t - 20) * 12), AltitudeFtMsl = 1000 + Math.Max(0, (t - 20) * 12), VerticalSpeedFpm = t < 20 ? 0 : 720, PitchDeg = t < 20 ? 0 : 8,
            BankDeg = 0, SlipDeg = 0, HeadingDegTrue = 90, HeadingDegMag = 90, CenterlineOffsetM = 0, RunwayAlongM = 30 + t * 20, ThrottleRatio = 1, FlapRatio = 0,
            EngineFailed = engineFailed, Paused = false, SimRate = 1, AircraftIcao = "C172",
        });

    /// <summary>
    /// The lesson that stops the engine, from the page's request to the connector: nothing is recorded without the student's agreement, the engine is failed
    /// only once the climb has passed 200 ft, the part then waits for the student, and what the school failed it repairs when the recording ends.
    /// </summary>
    [Fact]
    public async Task The_engine_failure_lesson_fails_the_engine_in_the_climb_only_after_the_student_agreed_and_repairs_it_at_the_end()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        Assert.IsType<WelcomeMessage>(await TestSchool.ReceiveAsync(socket));
        await school.FlyAsync(socket, ClimbOut(0, 1));
        var attempts = $"/api/courses/{TestSchool.ExtremeCourseId}/exercises/engine-failure/attempts";

        var refused = await school.Http.PostAsJsonAsync(attempts, new { partId = "land-ahead" });
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Contains("fails systems of your aircraft", await refused.Content.ReadAsStringAsync(), StringComparison.Ordinal);

        var started = await school.Http.PostAsJsonAsync(attempts, new { partId = "land-ahead", allowFailures = true });
        started.EnsureSuccessStatusCode();
        var id = (await started.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString()!;

        // The roll, the lift-off, and the climb: 200 ft is passed 36.7 s in, and the engine is to fail within 15 s of that.
        await school.FlyAsync(socket, ClimbOut(1, 53));

        // The first thing the school ever asks of the connector in this recording is that failure, and it names the engine alone.
        Assert.Equal([SimSystem.Engine], Assert.IsType<FailSystemsMessage>(await TestSchool.ReceiveAsync(socket)).Systems);
        Assert.Equal("climbing", await StepAsync(school));

        // The sim reports the engine failed and the student lowers the nose: the lesson goes on to the landing ahead.
        await school.FlyAsync(socket, ClimbOut(53, 57, engineFailed: true).Select(sample => sample with { PitchDeg = -2, AirspeedKt = 70, VerticalSpeedFpm = -700 }));
        Assert.Equal("ahead", await StepAsync(school));

        // Ending the recording repairs what the school failed, and nothing else.
        Assert.True((await school.Http.PostAsync($"/api/attempts/{id}/finish", null)).IsSuccessStatusCode);
        Assert.Equal([SimSystem.Engine], Assert.IsType<RepairSystemsMessage>(await TestSchool.ReceiveAsync(socket)).Systems);
    }

    private static async Task<string?> StepAsync(TestSchool school)
    {
        var task = (await school.LiveAsync()).GetProperty("attempt").GetProperty("grade").GetProperty("tasks")[0];
        return task.TryGetProperty("current", out var current) ? current.GetProperty("stepId").GetString() : throw new InvalidOperationException(task.GetRawText());
    }

    [Fact]
    public async Task A_part_with_its_own_weather_or_place_gets_that_and_a_crosswind_is_asked_for_relative_to_the_runway()
    {
        await using var school = await TestSchool.StartAsync();
        var socket = await school.ConnectAsync();
        Assert.IsType<WelcomeMessage>(await TestSchool.ReceiveAsync(socket));
        await school.FlyAsync(socket, TestSchool.LevelFlight(0, 1));
        var exercise = $"/api/courses/{TestSchool.ExtremeCourseId}/exercises";

        // The crosswind lesson gives each part its wind, straight across the runway in use from the left, which only the connector can turn into a direction.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"{exercise}/crosswind-landing/weather?part=maximum", null)).StatusCode);
        Assert.Equal(new SetWeatherMessage(15, 0, 0, 270), Assert.IsType<SetWeatherMessage>(await TestSchool.ReceiveAsync(socket)));
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"{exercise}/crosswind-landing/weather?part=rough", null)).StatusCode);
        Assert.Equal(new SetWeatherMessage(15, 0, 0.025, 270), Assert.IsType<SetWeatherMessage>(await TestSchool.ReceiveAsync(socket)));
        // No part named, or one that is not there: the exercise's own weather.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"{exercise}/crosswind-landing/weather", null)).StatusCode);
        Assert.Equal(new SetWeatherMessage(8, 0, 0, 270), Assert.IsType<SetWeatherMessage>(await TestSchool.ReceiveAsync(socket)));

        // The short field takes off from the runway and lands from final: each part has the aircraft placed for it.
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"{exercise}/short-field/setup?part=takeoff", null)).StatusCode);
        Assert.Equal("runway", Assert.IsType<SetUpFlightMessage>(await TestSchool.ReceiveAsync(socket)).Place);
        Assert.Equal(HttpStatusCode.NoContent, (await school.Http.PostAsync($"{exercise}/short-field/setup?part=landing", null)).StatusCode);
        // The landing is handed the path to its own aiming point, the numbers, and the takeoff names none.
        Assert.Equal(("final", 2.0, 50.0), Assert.IsType<SetUpFlightMessage>(await TestSchool.ReceiveAsync(socket)) is var place ? (place.Place, place.DistanceNm, place.AimPointM) : default);
        Assert.Null(TestSchool.Extreme.Find("short-field")!.SetUpFor("takeoff")!.AimPointM);
    }

    [Fact]
    public void A_failure_must_name_a_step_of_its_task()
    {
        var spec = EngineFailsInTheHold();
        var unknown = spec with { Tasks = [.. spec.Tasks.Select(t => t with { Failures = [.. t.Failures.Select(f => f with { Step = "nowhere" })] })] };
        Assert.Contains(SpecValidator.Problems(unknown), p => p.Contains("unknown step 'nowhere'", StringComparison.Ordinal));
    }
}
