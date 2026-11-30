using PositiveRate.Protocol;

namespace PositiveRate.Server;

/// <summary>
/// Warns once when fuel is down to the reserve, and again only after it has been topped up.
/// The reserve depends on the aircraft, so the course being flown gives it (its manifest's lowFuelKg):
/// nothing is watched until a course that names one is recorded on the flight.
/// </summary>
public sealed class FuelWatch
{
    public const string Prompt = "Low fuel. You are down to the thirty minute reserve. Land as soon as practical.";

    /// <summary>Topped up means this much above the reserve, so a reading that wavers around it doesn't warn again and again.</summary>
    private const double RefilledFactor = 1.2;

    private double? _lowKg;
    private bool _warned;

    /// <summary>Null stops watching.</summary>
    public void Watch(double? lowKg) => _lowKg = lowKg;

    public bool IsDue(TelemetrySample sample)
    {
        if (_lowKg is not { } low || sample.FuelLeftKg + sample.FuelRightKg is not { } fuel) return false;

        if (fuel > low * RefilledFactor) _warned = false;
        if (fuel >= low || _warned) return false;

        _warned = true;
        return true;
    }
}
