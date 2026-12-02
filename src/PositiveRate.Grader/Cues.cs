namespace PositiveRate.Grader;

/// <summary>
/// What the instructor says when a target has been missed for a few seconds: which one, and which way to correct.
/// It speaks by exception, as an instructor does: nothing while the student is inside the targets, one thing at a time, and never the same thing in a row.
/// Deterministic, like the rest of the guidance.
/// </summary>
public sealed class Cues
{
    /// <summary>A target must be missed this long before anything is said: a moment outside corrects itself.</summary>
    private const double AfterSeconds = 3;

    /// <summary>The same target is not named again sooner than this.</summary>
    private const double SameAgainSeconds = 12;

    /// <summary>Two cues are at least this far apart, whatever they are about.</summary>
    private const double BetweenSeconds = 6;

    private const string BankSteeper = "Bank. Steepen it.";
    private const string BankShallower = "Bank. Shallow it out.";
    private const string WingsLevel = "Wings level.";
    private const string Low = "Altitude. You are low.";
    private const string High = "Altitude. You are high.";
    private const string Slow = "Airspeed. You are slow.";
    private const string Fast = "Airspeed. You are fast.";
    private const string Climbing = "You are climbing.";
    private const string Descending = "You are descending.";
    private const string Ball = "Ball. Step on the ball.";
    private const string Heading = "Heading.";
    private const string RateLow = "Turn rate. A little more bank.";
    private const string RateHigh = "Turn rate. A little less bank.";
    private const string ComeLeft = "Centerline. Come left.";
    private const string ComeRight = "Centerline. Come right.";
    private const string PathHigh = "Glidepath. You are high.";
    private const string PathLow = "Glidepath. You are low.";
    private const string NoseDown = "Pitch. Lower the nose.";
    private const string NoseUp = "Pitch. Raise the nose.";
    private const string EaseOff = "Load factor. Ease the back pressure.";
    private const string PullMore = "Load factor. More back pressure.";
    private const string SlowDown = "Ground speed. Slow down.";
    private const string Faster = "Ground speed. A little faster.";
    private const string MorePower = "Power. Add a little.";
    private const string LessPower = "Power. Take a little off.";
    private const string Aligned = "Nose along the runway.";
    private const string Drifting = "You are drifting. Stop the drift.";
    private const string Sinking = "Sink rate. Ease the descent.";
    // The needle in front of the student already shows which way to fly: the cue names only which one to work.
    private const string CourseNeedle = "Course. Center the needle.";
    private const string Glideslope = "Glideslope. Center the needle.";
    private const string GpsGlidepath = "Glidepath. Center the needle.";

    /// <summary>A bank limit this small asks for level wings, a larger one for less bank.</summary>
    private const double LevelWingsDeg = 10;

    /// <summary>A lowest vertical speed this near zero asks for no descent at all, a lower one limits the sink rate.</summary>
    private const double NoDescentFpm = -100;

    /// <summary>
    /// How far inside a graded limit the instructor speaks, at most, for each quantity there is a cue for: a correction takes this much room.
    /// Never more than a third of the limit itself (<see cref="GradedBand"/>), so a tight limit keeps its middle quiet.
    /// </summary>
    private static readonly Dictionary<string, double> Margins = new()
    {
        ["airspeedKt"] = 3,
        ["altitudeFtMsl"] = 30,
        ["heightAboveRunwayFt"] = 30,
        ["heightFtAgl"] = 30,
        ["bankDeg"] = 3,
        ["verticalSpeedFpm"] = 100,
        ["slipDeg"] = 0.5,
        ["headingDegMag"] = 3,
        ["headingDegTrue"] = 3,
        ["yawRateDegS"] = 0.5,
        ["centerlineOffsetM"] = 3,
        ["glidepathDeg"] = 0.2,
        ["pitchDeg"] = 1,
        ["loadFactorG"] = 0.2,
        ["groundSpeedKt"] = 1,
        ["engineRpm"] = 50,
        ["runwayHeadingOffDeg"] = 2,
        ["runwayDriftKt"] = 1,
        ["nav1CdiDots"] = 0.25,
        ["gpsCdiDots"] = 0.25,
        ["nav1GlideslopeDots"] = 0.25,
        ["gpsGlidepathDots"] = 0.25,
    };

    /// <summary>Null for a quantity the instructor has no cue for.</summary>
    public static double? Margin(string field) => Margins.TryGetValue(field, out var margin) ? margin : null;

    /// <summary>Every cue there is. The school only speaks lines it knows, so these are listed for it.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        BankSteeper, BankShallower, WingsLevel, Low, High, Slow, Fast, Climbing, Descending, Ball, Heading, RateLow, RateHigh,
        ComeLeft, ComeRight, PathHigh, PathLow, NoseDown, NoseUp, EaseOff, PullMore, SlowDown, Faster, MorePower, LessPower, Aligned, Drifting, Sinking,
        CourseNeedle, Glideslope, GpsGlidepath,
    ];

    private readonly Dictionary<string, double> _missedSince = [];
    private readonly Dictionary<string, double> _saidAt = [];
    private double? _lastAt;

    public string? Next(IReadOnlyList<GoalStatus> goals, double t)
    {
        var missed = goals.Where(g => !g.Met && Line(g) is not null).Select(g => g.Field).ToHashSet();
        foreach (var back in _missedSince.Keys.Where(f => !missed.Contains(f)).ToList()) _missedSince.Remove(back);
        foreach (var field in missed) _missedSince.TryAdd(field, t);
        if (_lastAt is { } last && t - last < BetweenSeconds) return null;

        // The one missed longest is the one to fix first.
        var due = goals
            .Where(g => !g.Met && Line(g) is not null && t - _missedSince[g.Field] >= AfterSeconds && (!_saidAt.TryGetValue(g.Field, out var said) || t - said >= SameAgainSeconds))
            .OrderBy(g => _missedSince[g.Field])
            .FirstOrDefault();
        if (due is null) return null;

        (_saidAt[due.Field], _lastAt) = (t, t);
        return Line(due);
    }

    /// <summary>The targets were left behind: a new step, or the maneuver was ended. Nothing is owed for them.</summary>
    public void Forget() => _missedSince.Clear();

    /// <summary>Null for a target the instructor has no short word for.</summary>
    public static string? Line(GoalStatus goal)
    {
        var side = Side(goal);
        return goal.Field switch
        {
            "bankDeg" when goal.Op is "abs<=" => goal.Value <= LevelWingsDeg ? WingsLevel : BankShallower,
            "bankDeg" => side < 0 ? BankSteeper : side > 0 ? BankShallower : null,
            "altitudeFtMsl" or "heightAboveRunwayFt" or "heightFtAgl" => side < 0 ? Low : side > 0 ? High : null,
            "airspeedKt" => side < 0 ? Slow : side > 0 ? Fast : null,
            // Only where level is asked for: in a descent flown at a rate, "you are descending" would say nothing.
            "verticalSpeedFpm" when goal.Op is "abs<=" => side < 0 ? Descending : side > 0 ? Climbing : null,
            "verticalSpeedFpm" when goal.Op is ">=" => goal.Value >= NoDescentFpm ? Descending : Sinking,
            "slipDeg" => Ball,
            "headingDegMag" or "headingDegTrue" => Heading,
            "yawRateDegS" => side < 0 ? RateLow : side > 0 ? RateHigh : null,
            // Right of the centerline reads positive.
            "centerlineOffsetM" => side < 0 ? ComeRight : side > 0 ? ComeLeft : null,
            "glidepathDeg" => side < 0 ? PathLow : side > 0 ? PathHigh : null,
            "pitchDeg" => side < 0 ? NoseUp : side > 0 ? NoseDown : null,
            "loadFactorG" => side < 0 ? PullMore : side > 0 ? EaseOff : null,
            "groundSpeedKt" => side < 0 ? Faster : side > 0 ? SlowDown : null,
            "engineRpm" => side < 0 ? MorePower : side > 0 ? LessPower : null,
            "runwayHeadingOffDeg" => Aligned,
            "runwayDriftKt" => Drifting,
            "nav1CdiDots" or "gpsCdiDots" => CourseNeedle,
            "nav1GlideslopeDots" => Glideslope,
            "gpsGlidepathDots" => GpsGlidepath,
            _ => null,
        };
    }

    /// <summary>Whether the reading is under the target (-1) or over it (1). A bank or a turn rate is judged by how much of it there is, whichever side it is on.</summary>
    private static int Side(GoalStatus goal)
    {
        if (goal.Actual is not { } actual) return 0;

        var size = goal.Field is "bankDeg" or "yawRateDegS";
        return goal.Op switch
        {
            "near" => Math.Sign(size ? Math.Abs(actual) - Math.Abs(goal.Value) : actual - goal.Value),
            "absnear" => Math.Sign(Math.Abs(actual) - goal.Value),
            "abs<=" or "within" or "lost<=" => Math.Sign(actual),
            "<=" => 1,
            ">=" or "abs>=" => -1,
            _ => 0,
        };
    }
}
