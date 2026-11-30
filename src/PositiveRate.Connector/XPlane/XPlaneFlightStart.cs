using PositiveRate.Protocol;

namespace PositiveRate.Connector;

/// <summary>
/// Starts a new flight in X-Plane with the aircraft the student has loaded, standing at a given spot, engine stopped and everything off.
/// The only code that loads a flight. Whatever the server asks, it starts on the ground, at an airport X-Plane has, in the same aircraft,
/// and changes neither the weather nor the time.
/// </summary>
internal sealed class XPlaneFlightStart(XPlaneApi api, AirportDatabase? airports)
{
    /// <summary>A spot further than this from every airport is not a parking spot.</summary>
    private const double MaxFromAirportNm = 3;

    private const string AircraftPath = "sim/aircraft/view/acf_relative_path";
    private const string LiveryPath = "sim/aircraft/view/acf_livery_path";

    /// <returns>A short description of where the new flight was started.</returns>
    public async Task<string> StartAsync(StartFlightMessage request, CancellationToken ct)
    {
        if (!IsAPlace(request)) throw new InvalidOperationException("That is not a place on the ground: its latitude, longitude, or heading is out of range.");
        if (airports is null || (airports.Count == 0 && !airports.IsLoading))
            throw new InvalidOperationException("The X-Plane folder isn't set, so airports aren't available. Set it in Profile.");

        await airports.AirportsAsync();
        var airport = airports.Nearest(request.LatitudeDeg, request.LongitudeDeg, MaxFromAirportNm)
            ?? throw new InvalidOperationException("That place is at no airport your X-Plane has.");

        var flight = Flight(await api.ReadTextAsync(AircraftPath, ct), await api.ReadTextAsync(LiveryPath, ct), request);
        if (await api.StartFlightAsync(flight, ct) is { } error) throw new InvalidOperationException(Refusal(error));

        return $"A new flight was started at {airport.Name} ({airport.Ident}), with the engine stopped.";
    }

    internal static bool IsAPlace(StartFlightMessage request) =>
        request.LatitudeDeg is >= -90 and <= 90 && request.LongitudeDeg is >= -180 and <= 180 && request.HeadingDegTrue is >= 0 and <= 360;

    /// <summary>The flight as X-Plane's flight initialization API takes it. What is left out stays as X-Plane has it: fuel, payload, time, and weather.</summary>
    internal static object Flight(string aircraftPath, string liveryPath, StartFlightMessage request)
    {
        var start = new { latitude = request.LatitudeDeg, longitude = request.LongitudeDeg, heading_true = request.HeadingDegTrue };
        var engines = new { all_engines = new { running = false } };
        return LiveryName(liveryPath) is { } livery
            ? new { aircraft = (object)new { path = aircraftPath, livery }, lle_ground_start = start, engine_status = engines }
            : new { aircraft = (object)new { path = aircraftPath }, lle_ground_start = start, engine_status = engines };
    }

    /// <summary>X-Plane names a livery by its folder, and gives the path to that folder. The default paint has none.</summary>
    internal static string? LiveryName(string liveryPath) =>
        liveryPath.Split('/', '\\').LastOrDefault(part => part.Length > 0);

    private static string Refusal(string error) => error switch
    {
        "unsupported" => "This X-Plane cannot start a flight on request. X-Plane 12.4 or later is needed.",
        "missing_aircraft" or "missing_livery" => "X-Plane could not load your aircraft again. Start the flight in X-Plane yourself.",
        _ => $"X-Plane did not start the flight ({error}). Start it in X-Plane yourself.",
    };
}
