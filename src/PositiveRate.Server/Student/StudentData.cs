namespace PositiveRate.Server;

public sealed class StudentData(IFlightStore flights, ITelemetryStore telemetry, LiveFlights live, StudentService student)
{
    /// <summary>Deletes the student's flights, recordings, progress, and settings. The flight being flown right now stays: it is still being written.</summary>
    /// <exception cref="ConflictException">An exercise is being recorded.</exception>
    public ClearDataResponse Clear(string userId)
    {
        using var held = live.HoldStored();
        var session = live.ForUser(userId);
        if (session?.IsRecording == true) throw new ConflictException("End the exercise in progress first.");

        var gone = flights.ListFlights(userId).Select(f => f.Id).Where(id => id != session?.Flight.Id).ToList();
        flights.ClearUser(userId, session?.Flight.Id);
        foreach (var id in gone) telemetry.Delete(id);
        student.Changed(userId);
        return new ClearDataResponse(gone.Count, session is not null);
    }
}
