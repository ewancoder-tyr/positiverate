using System.Collections.Concurrent;
using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>The flights connected right now, from a connector's first sample until it goes away.</summary>
public sealed class LiveFlights(IFlightStore flights, IAttemptStore attempts, ITelemetryStore telemetry, TimeProvider clock)
{
    private readonly ConcurrentDictionary<string, FlightSession> _sessions = new();
    private readonly Lock _stored = new();

    /// <summary>
    /// Held while a recording starts, and while the stored data is cleared or restored: a recording that began between the check
    /// for one and the change would lose its row.
    /// </summary>
    public Lock.Scope HoldStored() => _stored.EnterScope();

    public FlightSession Begin(string userId, HelloMessage hello, Func<ServerMessage, Task> sendToConnector)
    {
        var flight = new Flight(Guid.NewGuid().ToString("N"), userId, hello.Aircraft, hello.Source, clock.GetUtcNow());
        flights.AddFlight(flight);
        var session = new FlightSession(flight, FlightRecorder.Begin(telemetry, flight.Id, flight.Source, flight.Aircraft, flight.StartedAt), sendToConnector, attempts, clock);
        _sessions[flight.Id] = session;
        return session;
    }

    /// <summary>A recording in progress is graded on what it has.</summary>
    public void End(FlightSession session)
    {
        _sessions.TryRemove(session.Flight.Id, out _);
        try
        {
            session.End();
        }
        finally
        {
            flights.EndFlight(session.Flight.Id, clock.GetUtcNow());
        }
    }

    public FlightSession? Find(string flightId) => _sessions.GetValueOrDefault(flightId);

    /// <summary>The courses are not changed while this is true.</summary>
    public bool AnyRecording => _sessions.Values.Any(s => s.IsRecording);

    public FlightSession? ForUser(string userId) => _sessions.Values.FirstOrDefault(s => s.Flight.UserId == userId);

    public FlightSession RequireForUser(string userId) =>
        ForUser(userId) ?? throw new ConflictException("No flight is connected. Load a flight in X-Plane first.");
}
