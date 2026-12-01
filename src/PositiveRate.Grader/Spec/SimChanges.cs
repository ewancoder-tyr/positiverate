using PositiveRate.Protocol;

namespace PositiveRate.Grader;

/// <summary>
/// The weather an exercise is written for, set apart from placing the aircraft.
/// A clear sky unless it asks for cloud. Left out of the file it is clear, calm, and smooth.
/// </summary>
/// <param name="WindFromDeg">Where the wind blows from, degrees true.</param>
/// <param name="Turbulence">0 is smooth air and 1 the roughest the sim has. The scale is steep: 0.05 is already moderate turbulence in a light aircraft, and the connector allows no more than 0.2.</param>
/// <param name="WindFromRunwayDeg">
/// Where the wind blows from, measured clockwise from the direction of the runway in use: 90 is straight across from the right, 270 from the left, 0 on the nose.
/// Given, it takes the place of <paramref name="WindFromDeg"/>, so a crosswind lesson is flown at any airport.
/// </param>
/// <param name="Cloud">
/// The aircraft is put inside one solid layer of cloud, so that nothing is seen outside and the exercise is flown by the instruments.
/// The wind and the rough air are still the ones given: cloud alone is calm and smooth.
/// </param>
public sealed record WeatherSpec(double WindKt = 0, double WindFromDeg = 0, double Turbulence = 0, double? WindFromRunwayDeg = null, bool Cloud = false);

/// <summary>
/// A place an exercise can be begun at, when the student asks for exactly that: a spot on the ground at one airport, where the sim
/// starts a new flight with the aircraft cold and dark. For the few exercises that follow a flight flown somewhere in particular.
/// Every exercise is still flown wherever the student is: this is only offered beside that, never done for them.
/// </summary>
/// <param name="Name">What the student is told the place is, such as the airport and its apron.</param>
public sealed record StartPlaceSpec(string Name, double LatitudeDeg, double LongitudeDeg, double HeadingDegTrue);

/// <summary>
/// A system the sim is asked to fail, without warning, while a task is flown: during the step named,
/// AfterSeconds after it was called, or at a random moment between AfterSeconds and UpToSeconds.
/// The step has to last longer than that, or the failure never comes.
/// </summary>
public sealed record FailureSpec
{
    /// <summary>What fails. Of several, one is picked at random, for the student to diagnose.</summary>
    public required IReadOnlyList<SimSystem> Systems { get; init; }

    public required string Step { get; init; }
    public double AfterSeconds { get; init; }
    public double? UpToSeconds { get; init; }
}
