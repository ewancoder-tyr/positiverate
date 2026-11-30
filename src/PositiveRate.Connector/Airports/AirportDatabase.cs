using System.Globalization;

namespace PositiveRate.Connector;

public sealed record RunwayEnd(string Name, double Lat, double Lon, double HeadingTrue, double LengthM);

public sealed record Airport(string Ident, string Name, double ElevationFt, double Lat, double Lon, IReadOnlyList<RunwayEnd> Ends);

/// <summary>Every airport X-Plane knows, read from its own data files. Add-on scenery replaces the default for the same airport.</summary>
public sealed class AirportDatabase
{
    private const double EarthRadiusM = 6371000;
    private const double MetersPerNm = 1852;
    private const string LandAirport = "1";
    private const string LandRunway = "100";

    private volatile Task<IReadOnlyList<Airport>> _airports;

    public AirportDatabase(string? xplanePath) => _airports = Start(xplanePath);

    public Task<IReadOnlyList<Airport>> AirportsAsync() => _airports;

    /// <summary>Null empties the database.</summary>
    public void Reload(string? xplanePath) => _airports = Start(xplanePath);

    /// <summary>Zero while still reading, or when no folder is set.</summary>
    public int Count => IsReady ? _airports.Result.Count : 0;

    public bool IsLoading => !_airports.IsCompleted;

    private static Task<IReadOnlyList<Airport>> Start(string? xplanePath) =>
        string.IsNullOrEmpty(xplanePath) ? Task.FromResult<IReadOnlyList<Airport>>([]) : Task.Run<IReadOnlyList<Airport>>(() => Load(xplanePath));

    public bool IsReady => _airports.IsCompletedSuccessfully;

    public Airport? Nearest(double lat, double lon, double withinNm)
    {
        var current = _airports;
        if (!current.IsCompletedSuccessfully) return null;

        Airport? best = null;
        var bestDistance = withinNm * MetersPerNm;
        foreach (var airport in current.Result)
        {
            var distance = DistanceM(lat, lon, airport.Lat, airport.Lon);
            if (distance < bestDistance) (best, bestDistance) = (airport, distance);
        }

        return best;
    }

    public static double DistanceM(double lat1, double lon1, double lat2, double lon2)
    {
        var x = double.DegreesToRadians(lon2 - lon1) * Math.Cos(double.DegreesToRadians((lat1 + lat2) / 2));
        var y = double.DegreesToRadians(lat2 - lat1);
        return EarthRadiusM * Math.Sqrt(x * x + y * y);
    }

    /// <summary>A point a distance along a true bearing, in meters.</summary>
    public static (double Lat, double Lon) Offset(double lat, double lon, double bearingDeg, double meters)
    {
        var bearing = double.DegreesToRadians(bearingDeg);
        var dLat = meters * Math.Cos(bearing) / EarthRadiusM;
        var dLon = meters * Math.Sin(bearing) / (EarthRadiusM * Math.Cos(double.DegreesToRadians(lat)));
        return (lat + double.RadiansToDegrees(dLat), lon + double.RadiansToDegrees(dLon));
    }

    private static List<Airport> Load(string xplanePath)
    {
        var byIdent = new Dictionary<string, Airport>();
        Read(Path.Combine(xplanePath, "Global Scenery", "Global Airports", "Earth nav data", "apt.dat"), byIdent);

        var custom = Path.Combine(xplanePath, "Custom Scenery");
        if (Directory.Exists(custom))
        {
            foreach (var pack in Directory.GetDirectories(custom))
            {
                try
                {
                    Read(Path.Combine(pack, "Earth nav data", "apt.dat"), byIdent);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // A scenery pack that can't be read leaves its airports as the default scenery has them.
                }
            }
        }

        return byIdent.Values.ToList();
    }

    private static void Read(string file, Dictionary<string, Airport> byIdent)
    {
        if (!File.Exists(file)) return;

        string? ident = null;
        string name = "";
        double elevation = 0;
        var ends = new List<RunwayEnd>();

        void Flush()
        {
            if (ident is not null && ends.Count > 0)
                byIdent[ident] = new Airport(ident, name, elevation, ends.Average(e => e.Lat), ends.Average(e => e.Lon), ends.ToList());
            ident = null;
            ends.Clear();
        }

        foreach (var line in File.ReadLines(file))
        {
            var code = Code(line);
            // A seaplane base or a heliport ends the airport before it, and has no runway the school can use.
            if (code is "16" or "17") Flush();
            if (code is not (LandAirport or LandRunway)) continue;

            var f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (code is LandAirport)
            {
                Flush();
                if (f.Length < 5 || !N(f[1], out elevation)) continue;
                ident = f[4];
                name = string.Join(' ', f.Skip(5));
            }
            else if (ident is not null && f.Length >= 22)
            {
                AddRunway(f, ends);
            }
        }

        Flush();
    }

    /// <summary>The row code a line begins with. Most of the file is rows the school never reads, so they are not split.</summary>
    private static ReadOnlySpan<char> Code(string line)
    {
        var end = line.AsSpan().IndexOfAny(' ', '\t');
        return end < 0 ? line : line.AsSpan(0, end);
    }

    /// <summary>A row with a number that can't be read is passed over: one bad row in an add-on scenery must not cost every airport.</summary>
    private static void AddRunway(string[] f, List<RunwayEnd> ends)
    {
        if (!(N(f[9], out var lat1) && N(f[10], out var lon1) && N(f[11], out var displaced1) && N(f[18], out var lat2) && N(f[19], out var lon2) && N(f[20], out var displaced2))) return;

        var length = DistanceM(lat1, lon1, lat2, lon2);
        var heading = Bearing(lat1, lon1, lat2, lon2);
        var (tLat1, tLon1) = Offset(lat1, lon1, heading, displaced1);
        var (tLat2, tLon2) = Offset(lat2, lon2, (heading + 180) % 360, displaced2);
        ends.Add(new RunwayEnd(f[8], tLat1, tLon1, heading, length - displaced1));
        ends.Add(new RunwayEnd(f[17], tLat2, tLon2, (heading + 180) % 360, length - displaced2));
    }

    private static double Bearing(double lat1, double lon1, double lat2, double lon2)
    {
        var x = double.DegreesToRadians(lon2 - lon1) * Math.Cos(double.DegreesToRadians((lat1 + lat2) / 2));
        var y = double.DegreesToRadians(lat2 - lat1);
        return (double.RadiansToDegrees(Math.Atan2(x, y)) + 360) % 360;
    }

    private static bool N(string s, out double value) => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
