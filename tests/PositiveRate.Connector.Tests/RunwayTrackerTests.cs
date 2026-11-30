using PositiveRate.Connector;
using Xunit;

namespace PositiveRate.Connector.Tests;

public sealed class RunwayTrackerTests : IDisposable
{
    private const double Lat = 39.0;
    private const double Lon = -122.9;

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "positiverate-tests-" + Guid.NewGuid().ToString("N"));

    public void Dispose() => Directory.Delete(_dir, true);

    private async Task<AirportDatabase> Database()
    {
        var folder = Path.Combine(_dir, "Global Scenery", "Global Airports", "Earth nav data");
        Directory.CreateDirectory(folder);
        // A runway running due east from (Lat, Lon).
        File.WriteAllLines(Path.Combine(folder, "apt.dat"),
        [
            "I", "1200 Version", "",
            "1 1000 0 0 TEST Test Field",
            "100 30 1 0 0.25 0 0 0 09 39.00000000 -122.90000000 0 0 1 0 0 0 27 39.00000000 -122.88000000 0 0 1 0 0 0",
            "99",
        ]);
        var database = new AirportDatabase(_dir);
        await database.AirportsAsync();
        return database;
    }

    [Fact]
    public async Task Finds_the_closest_airport_and_reads_its_runway_ends()
    {
        var airport = (await Database()).Nearest(Lat, Lon, 15)!;

        Assert.Equal("TEST", airport.Ident);
        Assert.Equal(["09", "27"], airport.Ends.Select(e => e.Name));
        Assert.Equal(90, airport.Ends[0].HeadingTrue, 0);
    }

    [Fact]
    public async Task A_row_that_cannot_be_read_costs_only_itself()
    {
        var folder = Path.Combine(_dir, "Global Scenery", "Global Airports", "Earth nav data");
        Directory.CreateDirectory(folder);
        File.WriteAllLines(Path.Combine(folder, "apt.dat"),
        [
            "I", "1200 Version", "",
            "1 1000 0 0 TEST Test Field",
            "100 30 1 0 0.25 0 0 0 09 39.00000000 -122.90000000 0 0 1 0 0 0 27 39.00000000 -122.88000000 0 0 1 0 0 0",
            "100 30 1 0 0.25 0 0 0 18 north -122.90000000 0 0 1 0 0 0 36 39.00000000 -122.88000000 0 0 1 0 0 0",
            "17 1000 0 0 HELI A heliport",
            "100 30 1 0 0.25 0 0 0 01 10.00000000 10.00000000 0 0 1 0 0 0 19 10.01000000 10.00000000 0 0 1 0 0 0",
            "1 high 0 0 BAD No elevation",
            "99",
        ]);
        var database = new AirportDatabase(_dir);

        var airport = Assert.Single(await database.AirportsAsync());

        Assert.Equal("TEST", airport.Ident);
        Assert.Equal(["09", "27"], airport.Ends.Select(e => e.Name));
    }

    [Fact]
    public async Task Measures_position_relative_to_the_runway()
    {
        var tracker = new RunwayTracker(await Database());

        // About 111 m north of the centerline, flying east: left of it, so negative.
        var fix = tracker.Update(0, Lat + 0.001, Lon - 0.01, 2000, 90, false, 80)!;

        Assert.Equal("09", fix.Runway);
        Assert.InRange(fix.CenterlineOffsetM, -113, -109);
        Assert.InRange(fix.AlongM, -870, -860);
        Assert.Equal(1000, fix.HeightFt, 0);
    }

    [Fact]
    public async Task Keeps_the_departure_runway_on_downwind_but_releases_it_after_stopping()
    {
        var tracker = new RunwayTracker(await Database());

        Assert.Equal("09", tracker.Update(0, Lat, Lon, 1000, 90, true, 40)!.Runway);
        Assert.Equal("09", tracker.Update(100, Lat + 0.01, Lon, 2000, 270, false, 90)!.Runway);

        tracker.Update(200, Lat, Lon, 1000, 270, true, 2);
        Assert.Equal("27", tracker.Update(300, Lat, Lon, 1000, 270, true, 2)!.Runway);
    }

    // Two runways running due east, their centerlines 200 m apart, 09L/27R to the north, and a runway crossing both from north to south.
    private const double MetersPerDegree = 111194.9;
    private const double Final = Lon - 0.02;

    private static double North(double meters) => Lat + meters / MetersPerDegree;

    private async Task<RunwayTracker> Parallels() => new(await ParallelsDatabase());

    private async Task<AirportDatabase> ParallelsDatabase()
    {
        var folder = Path.Combine(_dir, "Global Scenery", "Global Airports", "Earth nav data");
        Directory.CreateDirectory(folder);
        var left = North(200).ToString("F8", System.Globalization.CultureInfo.InvariantCulture);
        File.WriteAllLines(Path.Combine(folder, "apt.dat"),
        [
            "I", "1200 Version", "",
            "1 1000 0 0 TWIN Twin Field",
            $"100 30 1 0 0.25 0 0 0 09L {left} -122.90000000 0 0 1 0 0 0 27R {left} -122.88000000 0 0 1 0 0 0",
            "100 30 1 0 0.25 0 0 0 09R 39.00000000 -122.90000000 0 0 1 0 0 0 27L 39.00000000 -122.88000000 0 0 1 0 0 0",
            "100 30 1 0 0.25 0 0 0 18 39.00800000 -122.89000000 0 0 1 0 0 0 36 38.99400000 -122.89000000 0 0 1 0 0 0",
            "99",
        ]);
        var database = new AirportDatabase(_dir);
        await database.AirportsAsync();
        return database;
    }

    private static string Flying(RunwayTracker tracker, double time, double metersNorth, double heading = 90, double lon = Final) =>
        tracker.Update(time, North(metersNorth), lon, 1500, heading, false, 70)!.Runway;

    [Theory]
    [InlineData(0, 90, "09R")]
    [InlineData(200, 90, "09L")]
    [InlineData(0, 270, "27L")]
    [InlineData(200, 270, "27R")]
    public async Task On_the_ground_the_runway_is_the_parallel_the_aircraft_stands_on(double metersNorth, double heading, string runway)
    {
        var tracker = await Parallels();

        var fix = tracker.Update(0, North(metersNorth), Lon + 0.01, 1000, heading, true, 0)!;

        Assert.Equal(runway, fix.Runway);
        Assert.InRange(fix.CenterlineOffsetM, -1, 1);
        Assert.Equal(runway, tracker.InUse!.Value.End.Name);
    }

    [Theory]
    [InlineData(0, "09R", 0)]
    [InlineData(20, "09R", -20)]
    [InlineData(200, "09L", 0)]
    [InlineData(180, "09L", 20)]
    [InlineData(-300, "09R", 300)]
    [InlineData(500, "09L", -300)]
    public async Task On_final_the_runway_is_the_parallel_whose_centerline_is_closest(double metersNorth, string runway, double offset)
    {
        var tracker = await Parallels();

        var fix = tracker.Update(0, North(metersNorth), Final, 1500, 90, false, 70)!;

        Assert.Equal(runway, fix.Runway);
        // North of a centerline flown east is left of it: negative.
        Assert.InRange(fix.CenterlineOffsetM, offset - 1, offset + 1);
        Assert.InRange(fix.AlongM, -1740, -1720);
    }

    [Fact]
    public async Task The_heading_still_chooses_the_crossing_runway_and_the_end()
    {
        var tracker = await Parallels();

        // Where the crossing runway meets the left parallel.
        Assert.Equal("18", tracker.Update(0, North(200), Lon + 0.01, 1000, 180, true, 0)!.Runway);
        Assert.Equal("36", tracker.Update(1, North(200), Lon + 0.01, 1000, 0, true, 0)!.Runway);
        Assert.Equal("09L", tracker.Update(2, North(200), Lon + 0.01, 1000, 95, true, 0)!.Runway);
        Assert.Equal("27R", tracker.Update(3, North(200), Lon + 0.01, 1000, 265, true, 0)!.Runway);
    }

    [Fact]
    public async Task Between_the_two_centerlines_the_runway_in_use_is_kept()
    {
        var tracker = await Parallels();
        var time = 0.0;

        Assert.Equal("09R", Flying(tracker, time++, 0));
        // Wandering about the middle, 100 m from each: no change, whichever is closer by a little.
        foreach (var north in new double[] { 90, 105, 95, 110, 100, 120, 99, 101 }) Assert.Equal("09R", Flying(tracker, time++, north));

        // Five eighths of the way across, the other runway takes over, and keeps it on the way back to the middle.
        Assert.Equal("09L", Flying(tracker, time++, 130));
        foreach (var north in new double[] { 110, 95, 105, 90, 80, 100 }) Assert.Equal("09L", Flying(tracker, time++, north));

        Assert.Equal("09R", Flying(tracker, time++, 70));
    }

    [Fact]
    public async Task Crossing_one_parallel_to_land_on_the_other_changes_runway_once()
    {
        var tracker = await Parallels();
        var seen = new List<string>();
        var time = 0.0;

        // A base leg from the north, then a turn onto final for 09R that crosses the centerline of 09L.
        for (var north = 1200.0; north > 500; north -= 50) seen.Add(Flying(tracker, time++, north, heading: 180));
        for (var step = 0; step <= 50; step++) seen.Add(Flying(tracker, time++, 500 - (step * 10), heading: 180 - (step * 1.8)));
        for (var i = 0; i < 20; i++) seen.Add(Flying(tracker, time++, i % 2 == 0 ? 4 : -4));

        Assert.Equal(["18", "09L", "09R"], seen.Where((runway, i) => i == 0 || seen[i - 1] != runway));
    }

    [Fact]
    public async Task A_go_around_keeps_the_runway_of_the_approach()
    {
        var tracker = await Parallels();
        var time = 0.0;

        // Never on the ground here: placed on final for the left runway, a go-around drifting toward the right one, climbing over the field.
        for (var lon = Final; lon < Lon + 0.03; lon += 0.001)
            Assert.Equal("09L", tracker.Update(time++, North(200 - (60 * Math.Sin((lon - Final) * 60))), lon, 1100 + (time * 20), 88, false, 75)!.Runway);
    }

    [Fact]
    public async Task The_lock_is_taken_on_the_runway_the_aircraft_rolls_on()
    {
        var tracker = await Parallels();

        // Taxiing from the right runway toward the left, short of five eighths of the way: the right one is still in use.
        Assert.Equal("09R", tracker.Update(0, North(0), Lon, 1000, 90, true, 0)!.Runway);
        Assert.Equal("09R", tracker.Update(1, North(120), Lon, 1000, 90, true, 10)!.Runway);

        // Rolling there locks the closest, which is the left one, and the pattern keeps it: downwind beyond it, base across the other runway's final.
        Assert.Equal("09L", tracker.Update(2, North(120), Lon, 1000, 90, true, 30)!.Runway);
        Assert.Equal("09L", tracker.Update(3, North(200), Lon + 0.01, 1000, 90, true, 60)!.Runway);
        Assert.Equal("09L", Flying(tracker, 100, 1500, heading: 270));
        Assert.Equal("09L", Flying(tracker, 200, -400, heading: 0));
        Assert.Equal("09L", Flying(tracker, 210, -20, heading: 0));
        Assert.Equal("09L", Flying(tracker, 220, 190));
    }

    [Fact]
    public async Task A_lock_taken_on_one_parallel_moves_to_the_other_when_the_aircraft_lands_there()
    {
        var tracker = await Parallels();

        Assert.Equal("09R", tracker.Update(0, North(0), Lon, 1000, 90, true, 40)!.Runway);
        // Downwind right over the left runway: the departure runway is kept, as at any airport.
        Assert.Equal("09R", Flying(tracker, 100, 200, heading: 270, lon: Lon + 0.01));
        Assert.Equal("09R", Flying(tracker, 110, 1500, heading: 270));

        // Final for the left runway this time: lined up with it, it is the runway in use, through the touchdown and the roll.
        var fix = tracker.Update(200, North(205), Final, 1500, 90, false, 70)!;
        Assert.Equal("09L", fix.Runway);
        Assert.InRange(fix.CenterlineOffsetM, -6, -4);
        Assert.Equal("09L", tracker.Update(230, North(200), Lon + 0.002, 1000, 90, true, 50)!.Runway);
        Assert.Equal("09L", Flying(tracker, 300, 1500, heading: 270));
    }

    [Fact]
    public async Task A_set_up_keeps_to_the_parallel_in_use_and_the_wind_is_measured_from_it()
    {
        var database = await ParallelsDatabase();
        var airport = database.Nearest(Lat, Lon, 15)!;
        var tracker = new RunwayTracker(database);
        RunwayEnd End(string name) => airport.Ends.Single(e => e.Name == name);

        // Nothing in use yet: the runway the wind chose.
        Assert.Equal("09L", tracker.KeepingParallel(airport, End("09L")).Name);

        tracker.Update(0, North(0), Lon + 0.01, 1000, 90, true, 0);
        Assert.Equal("09R", tracker.InUse!.Value.End.Name);
        Assert.Equal("09R", tracker.KeepingParallel(airport, End("09L")).Name);
        // The wind choosing another direction is followed: the other end, or the crossing runway.
        Assert.Equal("27R", tracker.KeepingParallel(airport, End("27R")).Name);
        Assert.Equal("18", tracker.KeepingParallel(airport, End("18")).Name);

        // Placed on a runway, the tracker measures from that one.
        tracker.Lock(airport, End("09L"));
        Assert.Equal("09L", tracker.Update(1, North(200), Lon + 0.0001, 1000, 90, true, 0)!.Runway);
    }
}
