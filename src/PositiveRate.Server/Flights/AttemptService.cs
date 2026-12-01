using PositiveRate.Grader;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

public sealed class AttemptService(IAttemptStore store, AttemptSamples samples, CourseLibrary library, LiveFlights live, ProfileService profiles, TimeProvider clock, RecordingChains chains)
{
    /// <exception cref="ConflictException">The level asked for is more than one above the highest the student has passed.</exception>
    public Attempt Start(string userId, string courseId, string exerciseId, StartAttemptRequest request)
    {
        var course = library.Require(courseId);
        var spec = course.Find(exerciseId) ?? throw new ConflictException("This exercise can't be recorded yet.");
        var level = Math.Max(1, request.Level);
        if (level > 1 && spec.NoLadder) throw new ConflictException("This exercise has no levels above a pass.");
        if (level > Math.Min(Strictness.TopLevel, Mastery.Level(chains.Of(userId, courseId, exerciseId)) + 1)) throw new ConflictException("Pass the level before this one first.");
        RequireAgreement(spec, request.AllowFailures);

        using var held = live.HoldStored();
        return live.RequireForUser(userId).StartRecording(courseId, spec, profiles.Active(userId) with { Level = level }, request.AutoEnd, request.PartId, cues: request.Cues, climbs: request.Climb, repeat: course.IsDrill(exerciseId), lowFuelKg: course.Manifest.LowFuelKg);
    }

    /// <summary>
    /// Continues a finished recording on whatever flight is connected now.
    /// It is stored as its own recording naming the one it continues, and the two are shown and graded as one.
    /// </summary>
    /// <exception cref="ConflictException">It isn't finished, or its exercise is gone.</exception>
    public Attempt Resume(string userId, string attemptId, ResumeRequest request)
    {
        var recording = chains.Containing(userId, attemptId);
        var first = recording.First;
        var spec = library.SpecOf(first);
        if (spec is null || !recording.Finished) throw new ConflictException("This recording can't be continued.");
        RequireAgreement(spec, request.AllowFailures);

        var before = (recording.Grade?.Tries ?? []).Select(t => (t.PartId, t.Grade)).ToList();
        // Carries on where the climb stood: one level above the highest every part was passed at, or the lowest level flown when the lesson isn't passed yet.
        var passed = TryFlow.PassedLevel(spec.Parts.Select(p => p.Id).ToList(), before);
        var level = passed > 0 ? Math.Min(Strictness.TopLevel, passed + (request.Climb && !spec.NoLadder ? 1 : 0)) : before.Select(t => t.Grade.Level).DefaultIfEmpty(1).Min();
        var strictness = profiles.Active(userId) with { Level = level };
        using var held = live.HoldStored();
        return live.RequireForUser(userId).StartRecording(first.CourseId, spec, strictness, request.AutoEnd, request.PartId, (recording.Last.Id, before), request.Cues, request.Climb, library.Require(first.CourseId).IsDrill(first.ExerciseId), library.Require(first.CourseId).Manifest.LowFuelKg);
    }

    /// <param name="partId">Null: the part being flown is started over.</param>
    public void NewTry(string userId, string attemptId, string? partId = null) => Flight(userId).NewTry(attemptId, partId);

    public void SetAutoEnd(string userId, string attemptId, bool enabled) => Flight(userId).SetAutoEnd(attemptId, enabled);

    public void SetHelp(string userId, string attemptId, bool enabled) => Flight(userId).SetHelp(attemptId, enabled);

    public void SkipStep(string userId, string attemptId, string taskId, string stepId) => Flight(userId).SkipStep(attemptId, taskId, stepId);

    public void Finish(string userId, string attemptId) => Flight(userId).FinishRecording(attemptId);

    /// <summary>Cancels a running recording without grading it.</summary>
    public void Discard(string userId, string attemptId) => Flight(userId).DiscardRecording(attemptId);

    /// <summary>A named part with its own place gets that. A recording in progress ends first: the aircraft is about to be teleported.</summary>
    public Task SetUpAsync(string userId, string courseId, string exerciseId, string? partId = null)
    {
        var place = library.Require(courseId).Find(exerciseId)?.SetUpFor(partId) ?? throw new NotFoundException();
        return live.RequireForUser(userId).AskSetUpAsync(
            new SetUpFlightMessage(place.HeightAglFt, place.AirspeedKt, place.PitchDeg, place.ElevatorTrim, place.FlapRatio, place.Place, place.DistanceNm, place.AimPointM));
    }

    /// <summary>A named part with its own weather gets that. The aircraft is left alone, as placing the aircraft leaves the weather alone.</summary>
    public Task SetWeatherAsync(string userId, string courseId, string exerciseId, string? partId = null)
    {
        var weather = library.Require(courseId).Find(exerciseId)?.WeatherFor(partId) ?? throw new NotFoundException();
        return live.RequireForUser(userId).AskWeatherAsync(new SetWeatherMessage(weather.WindKt, weather.WindFromDeg, weather.Turbulence, weather.WindFromRunwayDeg, weather.Cloud));
    }

    /// <summary>
    /// Only for an exercise that names a place of its own, and only on the student's word: the sim loads a new flight there, cold and dark,
    /// and the flight they had is gone.
    /// </summary>
    /// <exception cref="ConflictException">The student has not confirmed it.</exception>
    public Task StartAtPlaceAsync(string userId, string courseId, string exerciseId, bool confirmed)
    {
        var place = library.Require(courseId).Find(exerciseId)?.StartPlace ?? throw new NotFoundException();
        if (!confirmed) throw new ConflictException("This loads a new flight in X-Plane and replaces the one you have. Ask for it from the lesson's page, where you confirm that.");
        return live.RequireForUser(userId).AskStartFlightAsync(new StartFlightMessage(place.LatitudeDeg, place.LongitudeDeg, place.HeadingDegTrue));
    }

    /// <summary>Nothing in the sim changes unless the student asked: an exercise that fails systems is recorded only once they agreed.</summary>
    private static void RequireAgreement(ExerciseSpec spec, bool allowFailures)
    {
        if (spec.FailsSystems && !allowFailures) throw new ConflictException("This lesson fails systems of your aircraft while you fly it. Begin it from the lesson's page, where you agree to that.");
    }

    /// <summary>
    /// Grades every sitting of a finished recording again from its raw telemetry, with today's exercise, grader, and strictness, each try at the level it was flown at.
    /// Only when the telemetry is kept in full: otherwise the grade stands.
    /// </summary>
    public void Regrade(string userId, string attemptId)
    {
        var recording = chains.Containing(userId, attemptId);
        var spec = library.SpecOf(recording.First);
        if (spec is null || !recording.Finished) throw new ConflictException("This recording can't be regraded.");

        // Every sitting is read before any grade is replaced: one whose telemetry is gone or cut short keeps every grade as it was.
        var flown = recording.Sittings.Select(sitting => (Sitting: sitting, Samples: samples.For(sitting))).ToList();
        if (flown.Any(f => !AttemptSamples.Cover(f.Sitting, f.Samples)))
            throw new ConflictException("The telemetry of this recording isn't kept in full, so it can't be graded again. Its grade stays as it is.");

        foreach (var (sitting, telemetry) in flown)
        {
            var grade = RecordingGrader.Grade(telemetry, spec, profiles.Active(userId) with { Level = sitting.Grade?.Level ?? 1 }, sitting.Skips, sitting.TryStarts);
            store.ReplaceGrade(sitting.Id, grade, clock.GetUtcNow());
        }
    }

    /// <summary>
    /// Deletes every sitting of a recording, with its grades and marks. The flights it was flown on, their telemetry, and their logged time stay,
    /// and so does the lesson's done tick, which is the student's to clear.
    /// </summary>
    /// <exception cref="ConflictException">The recording is still running: that one is canceled, not deleted.</exception>
    public void Delete(string userId, string attemptId)
    {
        var recording = chains.Containing(userId, attemptId);
        if (recording.Sittings.Any(s => s.Status == AttemptStatus.Recording)) throw new ConflictException("This recording is still running. Cancel it instead.");

        foreach (var sitting in recording.Sittings) store.DeleteAttempt(sitting.Id);
    }

    private FlightSession Flight(string userId) => live.ForUser(userId) ?? throw new ConflictException("That recording isn't running.");
}
