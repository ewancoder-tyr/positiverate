using PositiveRate.Protocol;

namespace PositiveRate.Replay;

/// <summary>One moment of a flight for the 3D replay.</summary>
public sealed record ReplaySample(
    double SimTimeS, double LatitudeDeg, double LongitudeDeg, double AltitudeFtMsl,
    double? HeightFtAgl, double? HeightAboveRunwayFt, double? PitchDeg, double? BankDeg, double? HeadingDegTrue,
    double? AirspeedKt, double? GroundSpeedKt, double? VerticalSpeedFpm, double? ThrottleRatio, double? FlapRatio, double? EngineRpm,
    double? SlipDeg, double? LoadFactorG, bool? OnGround,
    string? RunwayName, double? CenterlineOffsetM, double? RunwayAlongM, double? RunwayLengthM, double? GlidepathDeg,
    double? LiftN, double? DragN, double? SideForceN, double? ThrustN, double? TotalWeightKg, double? AlphaDeg, double? BetaDeg,
    double? FlapDeployedRatio, double? ElevatorDeg, double? AileronDeg, double? RudderDeg,
    double? WindVectorXMs, double? WindVectorZMs, double? WindUpMs, double? OutsideAirTempC, double? QnhHpa, double? VisibilitySm,
    double? CloudBase1FtMsl, double? CloudBase2FtMsl, double? CloudBase3FtMsl, double? CloudCover1, double? CloudCover2, double? CloudCover3, double? Rain)
{
    /// <returns>Null for a sample without a position: there is nowhere to draw it.</returns>
    public static ReplaySample? From(TelemetrySample s) =>
        s.LatitudeDeg is not { } latitude || s.LongitudeDeg is not { } longitude || s.AltitudeFtMsl is not { } altitude
            ? null
            : new ReplaySample(
                s.SimTimeS, latitude, longitude, altitude,
                s.HeightFtAgl, s.HeightAboveRunwayFt, s.PitchDeg, s.BankDeg, s.HeadingDegTrue,
                s.AirspeedKt, s.GroundSpeedKt, s.VerticalSpeedFpm, s.ThrottleRatio, s.FlapRatio, s.EngineRpm,
                s.SlipDeg, s.LoadFactorG, s.OnGround,
                s.RunwayName, s.CenterlineOffsetM, s.RunwayAlongM, s.RunwayLengthM, s.GlidepathDeg,
                s.LiftN, s.DragN, s.SideForceN, s.ThrustN, s.TotalWeightKg, s.AlphaDeg, s.BetaDeg,
                s.FlapDeployedRatio, s.ElevatorDeg, s.AileronDeg, s.RudderDeg,
                s.WindVectorXMs, s.WindVectorZMs, s.WindUpMs, s.OutsideAirTempC, s.QnhHpa, s.VisibilitySm,
                s.CloudBase1FtMsl, s.CloudBase2FtMsl, s.CloudBase3FtMsl, s.CloudCover1, s.CloudCover2, s.CloudCover3, s.Rain);
}
