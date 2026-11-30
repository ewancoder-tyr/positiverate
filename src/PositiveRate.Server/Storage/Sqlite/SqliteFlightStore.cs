using static PositiveRate.Server.SqliteDatabase;

namespace PositiveRate.Server;

public sealed class SqliteFlightStore(SqliteDatabase db) : IFlightStore
{
    public void AddFlight(Flight flight) =>
        db.Execute("INSERT INTO flights (id, user_id, aircraft, source, started_at) VALUES ($a, $b, $c, $d, $e)",
            flight.Id, flight.UserId, flight.Aircraft, flight.Source, Text(flight.StartedAt));

    public void EndFlight(string id, DateTimeOffset endedAt) =>
        db.Execute("UPDATE flights SET ended_at = $a WHERE id = $b", Text(endedAt), id);

    public IReadOnlyList<Flight> ListFlights(string userId) =>
        db.Query("SELECT id, user_id, aircraft, source, started_at, ended_at FROM flights WHERE user_id = $a ORDER BY started_at DESC", [userId],
            r => new Flight(r.GetString(0), r.GetString(1), TextOrNull(r, 2), r.GetString(3), Time(r.GetString(4)), TextOrNull(r, 5) is { } ended ? Time(ended) : null));

    public void ClearUser(string userId, string? keepFlightId) => db.InTransaction(run => Clear(run, userId, keepFlightId));

    /// <summary>Runs in a transaction the caller holds: a restored backup clears the same way.</summary>
    internal static void Clear(SqlStatement run, string userId, string? keepFlightId)
    {
        run("DELETE FROM log_cache WHERE flight_id IN (SELECT id FROM flights WHERE user_id = $a)", userId);
        run("DELETE FROM attempts WHERE user_id = $a", userId);
        run("DELETE FROM log_hidden WHERE user_id = $a", userId);
        run("DELETE FROM user_settings WHERE user_id = $a", userId);
        run("DELETE FROM lessons_done WHERE user_id = $a", userId);
        run("DELETE FROM exam_sittings WHERE user_id = $a", userId);
        run("DELETE FROM user_preferences WHERE user_id = $a", userId);
        run("DELETE FROM flights WHERE user_id = $a AND id <> $b", userId, keepFlightId ?? "");
    }
}
