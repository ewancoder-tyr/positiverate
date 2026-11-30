namespace PositiveRate.Server;

/// <summary>What a live state was made from. While it stays the same, there is nothing new to send.</summary>
public readonly record struct LiveStateKey(string? FlightId, int Flight, int Student, int Control);

/// <summary>What one of a student's devices shows right now: their flight, their progress, and who has the controls.</summary>
public sealed class LiveStates(LiveFlights live, StudentService student, DeviceControl control)
{
    public (LiveState State, LiveStateKey Key) For(string userId, string deviceId)
    {
        var studentVersion = student.Version(userId);
        var controlVersion = control.Version;
        var controls = control.For(userId, deviceId);
        var session = live.ForUser(userId);
        if (session is null)
            return (new LiveState(false, StudentVersion: studentVersion, Control: controls), new LiveStateKey(null, 0, studentVersion, controlVersion));

        var now = session.Snapshot();
        var last = now.Last;
        var state = new LiveState(
            Connected: true,
            FlightId: session.Flight.Id,
            Aircraft: session.Flight.Aircraft,
            SimTimeS: last?.SimTimeS,
            AirspeedKt: last?.AirspeedKt,
            PitchDeg: last?.PitchDeg,
            BankDeg: last?.BankDeg,
            VerticalSpeedFpm: last?.VerticalSpeedFpm,
            AirportIdent: last?.AirportIdent,
            RunwayName: last?.RunwayName,
            CenterlineOffsetM: last?.CenterlineOffsetM,
            FuelKg: last?.FuelLeftKg + last?.FuelRightKg,
            OnGround: last?.OnGround,
            SetUp: now.SetUp,
            Weather: now.Weather,
            Failure: now.Failure,
            StartFlight: now.StartFlight,
            Attempt: now.Attempt,
            Prompts: now.Prompts,
            Press: now.Press,
            StudentVersion: studentVersion,
            Control: controls);
        return (state, new LiveStateKey(session.Flight.Id, now.Version, studentVersion, controlVersion));
    }
}
