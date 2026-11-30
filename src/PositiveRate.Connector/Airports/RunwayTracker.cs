namespace PositiveRate.Connector;

public sealed record RunwayFix(string Airport, string Runway, double CenterlineOffsetM, double AlongM, double HeightFt, double? GlidepathDeg, double LengthM, double HeadingTrue);

/// <summary>
/// Works out which runway the aircraft is using and where it is relative to it, and sticks to one runway once it's in use.
/// The rule for the runway in use: the heading chooses the direction (and so between the two ends of a runway and between
/// crossing runways); among parallels of that direction, the closest centerline wins.
/// </summary>
public sealed class RunwayTracker(AirportDatabase database)
{
    private const double SearchNm = 15;
    private const double UnlockM = 20 * 1852;
    private const double RescanSeconds = 5;
    private const double RollLockKt = 25;
    private const double StoppedKt = 5;
    private const double AimPointM = 305;
    /// <summary>Runway ends whose directions differ by no more than this are parallels: the position decides between them, not the heading.</summary>
    private const double ParallelDeg = 10;
    /// <summary>A runway kept through the pattern gives way to its parallel only while the aircraft flies along it: on final, over it, or on it, never on downwind or base.</summary>
    private const double AlongDeg = 30;
    /// <summary>
    /// The runway in use gives way to a parallel once that one is closer by this share of the distance between the two centerlines:
    /// five eighths of the way across. Between the two, or crossing one to reach the other, the choice changes once and does not flicker.
    /// </summary>
    private const double GiveWayShare = 0.25;

    private Airport? _airport;
    private RunwayEnd? _locked;
    private double _nextScan;
    private RunwayEnd? _inUse;

    public void Lock(Airport airport, RunwayEnd end)
    {
        _airport = airport;
        _locked = end;
        _inUse = end;
    }

    /// <summary>
    /// The runway to place the aircraft on when the wind chose this one: its parallel that the aircraft is using, if any,
    /// so a set-up at an airport with parallel runways stays on the student's runway instead of taking the first of equals.
    /// </summary>
    public RunwayEnd KeepingParallel(Airport airport, RunwayEnd end) =>
        InUse is { } inUse && inUse.Airport.Ident == airport.Ident && airport.Ends.Contains(inUse.End) && Off(inUse.End.HeadingTrue, end.HeadingTrue) <= ParallelDeg ? inUse.End : end;

    /// <summary>The runway the aircraft is on or lined up with, as of the last sample. A wind given relative to "the runway in use" is measured from it.</summary>
    public (Airport Airport, RunwayEnd End)? InUse => _airport is { } airport && _inUse is { } end ? (airport, end) : null;

    /// <summary>
    /// The runway a wind was last set across. Placing the aircraft at that airport takes this runway, not the one most into the wind,
    /// or the crosswind a lesson asked for would be flown as a headwind on another runway. Null once a wind is set by its true direction.
    /// </summary>
    public (Airport Airport, RunwayEnd End)? WindAcross { get; set; }

    public RunwayFix? Update(double simTime, double lat, double lon, double altitudeFt, double headingTrue, bool onGround, double groundSpeedKt)
    {
        if (_locked is not null && AirportDatabase.DistanceM(lat, lon, _locked.Lat, _locked.Lon) > UnlockM) _locked = null;
        // Stopped on the ground: the next departure may use a different runway.
        if (_locked is not null && onGround && groundSpeedKt < StoppedKt) _locked = null;

        if (_locked is null && simTime >= _nextScan)
        {
            _airport = database.Nearest(lat, lon, SearchNm);
            _nextScan = simTime + RescanSeconds;
        }

        if (_airport is null) return null;

        var end = Choose(_airport, lat, lon, headingTrue);
        if (_locked is not null) _locked = end;
        // A lock is taken on the runway the aircraft is rolling on, whichever was in use until now.
        else if (onGround && groundSpeedKt >= RollLockKt) _locked = end = Parallels(_airport, end).MinBy(e => Math.Abs(Position(e, lat, lon).Cross))!;
        _inUse = end;

        var (along, cross) = Position(end, lat, lon);
        var height = altitudeFt - _airport.ElevationFt;
        var toAim = AimPointM - along;
        double? glide = toAim > 50 && height > 0 ? double.RadiansToDegrees(Math.Atan2(height * 0.3048, toAim)) : null;
        return new RunwayFix(_airport.Ident, end.Name, cross, along, height, glide, end.LengthM, end.HeadingTrue);
    }

    private RunwayEnd Choose(Airport airport, double lat, double lon, double headingTrue)
    {
        if (_locked is { } locked && Off(headingTrue, locked.HeadingTrue) > AlongDeg) return locked;

        var byHeading = _locked ?? airport.Ends.MinBy(e => Math.Abs(((headingTrue - e.HeadingTrue + 540) % 360) - 180))!;
        var parallels = Parallels(airport, byHeading);
        if (parallels.Count == 1) return byHeading;

        var nearest = parallels.MinBy(e => Math.Abs(Position(e, lat, lon).Cross))!;
        var current = _locked ?? _inUse;
        if (current is null || current == nearest || !parallels.Contains(current)) return nearest;

        var (currentCross, nearestCross) = (Position(current, lat, lon).Cross, Position(nearest, lat, lon).Cross);
        return Math.Abs(currentCross) - Math.Abs(nearestCross) > GiveWayShare * Math.Abs(currentCross - nearestCross) ? nearest : current;
    }

    /// <summary>The runway ends of one direction: the end itself and every parallel of it. Never the other end of a runway.</summary>
    private static List<RunwayEnd> Parallels(Airport airport, RunwayEnd end) =>
        airport.Ends.Where(e => Off(e.HeadingTrue, end.HeadingTrue) <= ParallelDeg).ToList();

    private static double Off(double headingA, double headingB) => Math.Abs(((headingA - headingB + 540) % 360) - 180);

    /// <summary>Meters past the threshold along the runway, and meters right of its centerline.</summary>
    private static (double Along, double Cross) Position(RunwayEnd end, double lat, double lon)
    {
        var east = AirportDatabase.DistanceM(end.Lat, end.Lon, end.Lat, lon) * Math.Sign(lon - end.Lon);
        var north = AirportDatabase.DistanceM(end.Lat, end.Lon, lat, end.Lon) * Math.Sign(lat - end.Lat);
        var h = double.DegreesToRadians(end.HeadingTrue);
        return (east * Math.Sin(h) + north * Math.Cos(h), east * Math.Cos(h) - north * Math.Sin(h));
    }
}
