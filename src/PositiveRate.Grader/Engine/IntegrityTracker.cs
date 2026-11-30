using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>
/// Watches for what makes a recording not count: time acceleration, repositioning, replay, a crash, or the ground in an airborne exercise.
/// A recording may begin on the ground, before the takeoff: only coming back down after flying, or never leaving at all, voids it.
/// </summary>
public sealed class IntegrityTracker(ExerciseSpec spec)
{
    private const double TeleportSpeedKt = 800;
    private const double EarthRadiusNm = 3440.065;
    private const double MinStepSeconds = 0.05;

    private double? _paused;
    private double? _accelerated;
    private bool _startedOnGround;
    private bool _flown;
    private double? _landed;
    private double? _replay;
    private double? _repositioned;
    private double? _crashed;
    private string? _aircraft;
    private TelemetrySample? _previous;

    public void Add(TelemetrySample sample)
    {
        var t = sample.SimTimeS;
        if (sample.Paused == true) _paused ??= t;
        // While paused the sim reports a rate of 0, which is the pause and not acceleration.
        if (sample.SimRate is > 1.01) _accelerated ??= t;
        if (sample.OnGround == false) _flown = true;
        else if (sample.OnGround == true && _flown) _landed ??= t;
        else if (sample.OnGround == true) _startedOnGround = true;
        if (sample.InReplay == true) _replay ??= t;
        if (sample.Crashed == true) _crashed ??= t;
        _aircraft ??= sample.AircraftIcao;
        if (_previous is not null && IsTeleport(_previous, sample)) _repositioned ??= t;
        _previous = sample;
    }

    /// <param name="until">Once every task is done, whatever the student does next is free flying and can't void the exercise.</param>
    public Integrity Result(double? until)
    {
        bool Happened(double? at) => at is { } t && (until is not { } end || t <= end);

        var issues = new List<string>();
        var notes = new List<string>();
        // A pause is recorded for honest logged time, but it doesn't void the attempt.
        if (Happened(_paused)) notes.Add("The sim was paused during this recording. It still counts, but paused time doesn't go toward logged hours.");
        if (_aircraft is not null && !string.Equals(_aircraft, spec.Aircraft, StringComparison.OrdinalIgnoreCase))
            notes.Add($"This exercise is written for the {spec.Aircraft}, and this recording was flown in a {_aircraft}. Its speeds and limits may not suit that aircraft.");
        if (Happened(_accelerated)) issues.Add("Time acceleration was used during this recording.");
        if (!spec.AllowGround && Happened(_landed)) issues.Add("The aircraft came back to the ground during this recording.");
        if (!spec.AllowGround && _startedOnGround && !_flown) issues.Add("The aircraft never left the ground during this recording.");
        if (Happened(_replay)) issues.Add("This recording includes replay mode.");
        if (Happened(_repositioned)) issues.Add("The aircraft was repositioned during this recording.");
        if (Happened(_crashed)) issues.Add("The aircraft crashed during this recording.");
        return new Integrity(issues.Count == 0, issues, notes);
    }

    /// <summary>Whether the aircraft moved between two samples faster than it could have flown.</summary>
    public static bool IsTeleport(TelemetrySample a, TelemetrySample b)
    {
        if (a.LatitudeDeg is not { } lat1 || a.LongitudeDeg is not { } lon1 || b.LatitudeDeg is not { } lat2 || b.LongitudeDeg is not { } lon2) return false;

        var dLat = double.DegreesToRadians(lat2 - lat1);
        var dLon = double.DegreesToRadians(lon2 - lon1);
        var h = Math.Pow(Math.Sin(dLat / 2), 2)
            + Math.Cos(double.DegreesToRadians(lat1)) * Math.Cos(double.DegreesToRadians(lat2)) * Math.Pow(Math.Sin(dLon / 2), 2);
        var distanceNm = 2 * EarthRadiusNm * Math.Asin(Math.Min(1, Math.Sqrt(h)));
        var hours = Math.Max(b.SimTimeS - a.SimTimeS, MinStepSeconds) / 3600;
        return distanceNm / hours > TeleportSpeedKt;
    }
}
