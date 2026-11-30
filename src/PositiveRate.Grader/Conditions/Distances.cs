using System.Text.Json.Serialization;
using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>
/// A condition on how far the aircraft is, over the ground, from where it was at an earlier moment.
/// The field is the latitude, and the longitude is read with it.
/// </summary>
public abstract record DistanceCondition : ConditionSpec
{
    private const double EarthRadiusNm = 3440.065;

    /// <summary>The step whose end the distance is measured from. Left out, it is measured from this step's start.</summary>
    public string? Other { get; init; }

    [JsonIgnore]
    public override IEnumerable<string> StepsReferenced => Other is null ? [] : [Other];

    private TelemetrySample Reference(StepFrame frame) =>
        Other is not null && frame.StepEnds.TryGetValue(Other, out var end) ? end : frame.StepStart;

    /// <summary>The great-circle distance from the reference point, or null when a position is unknown.</summary>
    protected double? DistanceNm(TelemetrySample sample, StepFrame frame)
    {
        var from = Reference(frame);
        if (sample.LatitudeDeg is not { } lat || sample.LongitudeDeg is not { } lon || from.LatitudeDeg is not { } lat0 || from.LongitudeDeg is not { } lon0) return null;
        var (p, p0) = (Radians(lat), Radians(lat0));
        var a = Math.Pow(Math.Sin((p - p0) / 2), 2) + Math.Cos(p) * Math.Cos(p0) * Math.Pow(Math.Sin(Radians(lon - lon0) / 2), 2);
        return 2 * EarthRadiusNm * Math.Asin(Math.Min(1, Math.Sqrt(a)));
    }

    public override GoalStatus Progress(TelemetrySample latest, StepFrame frame, TelemetrySample? heldFrom) =>
        new(Field.Name, Op, Value, Tolerance, DistanceNm(latest, frame), Holds(latest, frame));

    private static double Radians(double degrees) => degrees * Math.PI / 180;
}

[SpecType("traveled", "The aircraft is at least the value, in nautical miles, from where it was when the step began or when the step named in 'other' ended. The field is latitudeDeg.")]
public sealed record TraveledCondition : DistanceCondition
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => DistanceNm(sample, frame) is not { } nm || nm >= Value;
}

[SpecType("backWithin", "The aircraft is within the value, in nautical miles, of where it was when the step began or when the step named in 'other' ended. The field is latitudeDeg.")]
public sealed record BackWithinCondition : DistanceCondition
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => DistanceNm(sample, frame) is not { } nm || nm <= Value;
}

/// <summary>The same distances in metres, for moving about on the ground.</summary>
public abstract record GroundDistanceCondition : DistanceCondition
{
    private const double MetersPerNm = 1852;

    protected double? Meters(TelemetrySample sample, StepFrame frame) => DistanceNm(sample, frame) * MetersPerNm;

    public override GoalStatus Progress(TelemetrySample latest, StepFrame frame, TelemetrySample? heldFrom) =>
        new(Field.Name, Op, Value, Tolerance, Meters(latest, frame), Holds(latest, frame));
}

[SpecType("away>=", "The aircraft is at least the value, in metres, from where it was when the step began or when the step named in 'other' ended. The field is latitudeDeg.")]
public sealed record AwayAtLeastCondition : GroundDistanceCondition
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Meters(sample, frame) is not { } m || m >= Value;
}

[SpecType("away<=", "The aircraft is within the value, in metres, of where it was when the step began or when the step named in 'other' ended. The field is latitudeDeg.")]
public sealed record AwayAtMostCondition : GroundDistanceCondition
{
    protected override bool Test(double value, TelemetrySample sample, StepFrame frame) => Meters(sample, frame) is not { } m || m <= Value;
}
