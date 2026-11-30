using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>A landing is a return to the ground after at least <see cref="MinAirborneSeconds"/> in the air.</summary>
internal sealed class LandingCounter
{
    private const double MinAirborneSeconds = 5;

    /// <summary>The sim declares a crash a moment after the aircraft meets the ground, so a touchdown this soon before one was the crash itself.</summary>
    private const double CrashFollowsTouchdownSeconds = 10;

    private double _airborneRun;
    private double? _lastLandingSimS;

    public int Landings { get; private set; }

    /// <param name="dt">Sim seconds since the sample before.</param>
    public void Take(TelemetrySample sample, double dt, bool wasAirborne)
    {
        var airborne = sample.OnGround == false;
        if (airborne) _airborneRun += dt;
        if (wasAirborne && !airborne)
        {
            if (_airborneRun >= MinAirborneSeconds)
            {
                Landings++;
                _lastLandingSimS = sample.SimTimeS;
            }

            _airborneRun = 0;
        }

        if (sample.Crashed == true && _lastLandingSimS is { } landed && sample.SimTimeS - landed <= CrashFollowsTouchdownSeconds)
        {
            Landings--;
            _lastLandingSimS = null;
        }
    }
}
