using PositiveRate.Protocol;

namespace PositiveRate.Connector;

/// <summary>
/// The aircraft and the wind as seen from the runway in use. What a crosswind landing is judged by is measured toward
/// the side the wind comes from, so a lesson reads the same whichever side that is.
/// </summary>
public static class RunwayWind
{
    private const double MpsToKnots = 1.943844;

    /// <summary>Below this a crosswind has no side worth naming: gusts in calm air swing either way.</summary>
    public const double SideFromKt = 2;

    public static TelemetrySample Apply(TelemetrySample sample, double runwayHeadingTrue)
    {
        var runway = double.DegreesToRadians(runwayHeadingTrue);
        // X-Plane's wind vector points where the air is going: X east, Z south.
        double? crosswind = sample is { WindVectorXMs: { } x, WindVectorZMs: { } z } ? -(x * Math.Cos(runway) + z * Math.Sin(runway)) * MpsToKnots : null;
        double? headwind = sample is { WindVectorXMs: { } wx, WindVectorZMs: { } wz } ? -(wx * Math.Sin(runway) - wz * Math.Cos(runway)) * MpsToKnots : null;
        // 1 with the wind from the right, -1 from the left, and none in a crosswind too light to have a side.
        int? side = crosswind is { } c && Math.Abs(c) >= SideFromKt ? Math.Sign(c) : null;

        return sample with
        {
            RunwayHeadingOffDeg = sample.HeadingDegTrue is { } heading ? Signed(heading - runwayHeadingTrue) : null,
            RunwayDriftKt = sample is { TrackDegTrue: { } track, GroundSpeedKt: { } speed } ? speed * Math.Sin(double.DegreesToRadians(track - runwayHeadingTrue)) : null,
            CrosswindKt = crosswind,
            HeadwindKt = headwind,
            BankIntoWindDeg = side * sample.BankDeg,
            RollIntoWindRatio = side * sample.YokeRollRatio,
            DownwindGearOnGround = side is null ? null : side > 0 ? sample.LeftGearOnGround : sample.RightGearOnGround,
        };
    }

    /// <summary>An angle brought into -180 to 180.</summary>
    private static double Signed(double degrees) => ((degrees % 360) + 540) % 360 - 180;
}
