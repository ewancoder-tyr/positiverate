using System.Text.Json;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Connector.Tests;

/// <summary>The new flight X-Plane is asked for: the student's own aircraft, on the ground at the spot, engine stopped, and nothing else said.</summary>
public class FlightStartTests
{
    private static readonly StartFlightMessage Apron = new(47.487151, 9.562412, 277.4);

    private static JsonElement Asked(string aircraft, string livery) =>
        JsonSerializer.SerializeToElement(XPlaneFlightStart.Flight(aircraft, livery, Apron));

    [Fact]
    public void The_flight_is_the_same_aircraft_on_the_ground_at_the_spot_with_the_engine_stopped()
    {
        var flight = Asked("Aircraft/Laminar Research/Cessna 172 SP/Cessna_172SP.acf", "");

        Assert.Equal("Aircraft/Laminar Research/Cessna 172 SP/Cessna_172SP.acf", flight.GetProperty("aircraft").GetProperty("path").GetString());
        Assert.False(flight.GetProperty("aircraft").TryGetProperty("livery", out _));
        var start = flight.GetProperty("lle_ground_start");
        Assert.Equal((47.487151, 9.562412, 277.4), (start.GetProperty("latitude").GetDouble(), start.GetProperty("longitude").GetDouble(), start.GetProperty("heading_true").GetDouble()));
        Assert.False(flight.GetProperty("engine_status").GetProperty("all_engines").GetProperty("running").GetBoolean());
        // Fuel, payload, time, and weather stay as the student has them: nothing but these three is asked for.
        Assert.Equal(["aircraft", "lle_ground_start", "engine_status"], flight.EnumerateObject().Select(p => p.Name));
    }

    [Theory]
    [InlineData("Aircraft/Laminar Research/Cessna 172 SP/liveries/N172SP/", "N172SP")]
    [InlineData("Aircraft\\Cessna 172 SP\\liveries\\Blue stripes\\", "Blue stripes")]
    public void The_paint_the_student_flies_is_kept(string path, string livery)
    {
        Assert.Equal(livery, Asked("a.acf", path).GetProperty("aircraft").GetProperty("livery").GetString());
    }

    [Theory]
    [InlineData(91, 0, 0)]
    [InlineData(0, 181, 0)]
    [InlineData(0, 0, 361)]
    [InlineData(double.NaN, 0, 0)]
    public void A_place_that_is_nowhere_on_earth_is_refused(double latitude, double longitude, double heading)
    {
        Assert.False(XPlaneFlightStart.IsAPlace(new StartFlightMessage(latitude, longitude, heading)));
        Assert.True(XPlaneFlightStart.IsAPlace(Apron));
    }
}
