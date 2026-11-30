namespace PositiveRate.Server;

/// <summary>One flight per connection of a connector.</summary>
public interface IFlightStore
{
    void AddFlight(Flight flight);
    void EndFlight(string id, DateTimeOffset endedAt);
    IReadOnlyList<Flight> ListFlights(string userId);

    /// <summary>Deletes everything of the user's, in every store, except one flight that is still being flown.</summary>
    void ClearUser(string userId, string? keepFlightId);
}
