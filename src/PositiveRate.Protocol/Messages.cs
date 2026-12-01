using System.Text.Json;
using System.Text.Json.Serialization;

namespace PositiveRate.Protocol;

public static class ProtocolInfo
{
    public const int Version = 2;

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}

/// <summary>Connector to server.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(HelloMessage), "hello")]
[JsonDerivedType(typeof(SampleMessage), "sample")]
[JsonDerivedType(typeof(SetUpResultMessage), "set-up-result")]
[JsonDerivedType(typeof(WeatherResultMessage), "weather-result")]
[JsonDerivedType(typeof(FailureResultMessage), "failure-result")]
[JsonDerivedType(typeof(StartFlightResultMessage), "start-flight-result")]
[JsonDerivedType(typeof(TerrainMessage), "terrain")]
public closed record ConnectorMessage;

public sealed record HelloMessage(int ProtocolVersion, string Source, string? Aircraft) : ConnectorMessage;

public sealed record SampleMessage(TelemetrySample Sample) : ConnectorMessage;

public sealed record SetUpResultMessage(bool Ok, string Note) : ConnectorMessage;

public sealed record WeatherResultMessage(bool Ok, string Note) : ConnectorMessage;

public sealed record StartFlightResultMessage(bool Ok, string Note) : ConnectorMessage;

/// <summary>Sent only when a system could not be failed or repaired. A failure that worked shows in the telemetry.</summary>
public sealed record FailureResultMessage(bool Ok, string Note) : ConnectorMessage;

/// <summary>
/// The sim's ground heights over one square degree, sent once per square, so a replay can show the land as the sim had it.
/// Whole meters above sea level on a grid that includes both edges, south row first and west to east within a row,
/// encoded by <see cref="TerrainHeights"/>.
/// </summary>
public sealed record TerrainMessage(int SouthDeg, int WestDeg, int Width, int Height, string Heights) : ConnectorMessage;

/// <summary>Server to connector. This is the complete list of what a server can ask of a connector.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(WelcomeMessage), "welcome")]
[JsonDerivedType(typeof(RejectedMessage), "rejected")]
[JsonDerivedType(typeof(SetUpFlightMessage), "set-up-flight")]
[JsonDerivedType(typeof(SetWeatherMessage), "set-weather")]
[JsonDerivedType(typeof(StartFlightMessage), "start-flight")]
[JsonDerivedType(typeof(FailSystemsMessage), "fail-systems")]
[JsonDerivedType(typeof(RepairSystemsMessage), "repair-systems")]
public closed record ServerMessage;

public sealed record WelcomeMessage(int ProtocolVersion) : ServerMessage;

public sealed record RejectedMessage(string Reason) : ServerMessage;

/// <summary>
/// The connector applies its own limits and may refuse. Place "parked" moves nothing and only starts a stopped engine.
/// The weather is never touched.
/// </summary>
public sealed record SetUpFlightMessage(double HeightAglFt, double AirspeedKt, double PitchDeg, double ElevatorTrim, double FlapRatio, string? Place = null, double? DistanceNm = null, double? AimPointM = null) : ServerMessage;

/// <summary>
/// A clear sky with nothing falling, or one solid layer of cloud around the aircraft, plus the wind and rough air given. The aircraft is never touched.
/// The connector applies its own limits and may refuse.
/// </summary>
/// <param name="WindFromDeg">Degrees true.</param>
/// <param name="Turbulence">0 is smooth air and 1 the roughest the sim has. The scale is steep: 0.05 is already moderate turbulence in a light aircraft.</param>
/// <param name="WindFromRunwayDeg">
/// Clockwise from the direction of the runway in use (90 is straight across from the right). Given, it replaces
/// <paramref name="WindFromDeg"/>: the connector knows the runway, and the server never does.
/// </param>
/// <param name="Cloud">A solid layer of cloud around where the aircraft is now, to take the view outside away. Where it begins and ends is the connector's to say.</param>
public sealed record SetWeatherMessage(double WindKt = 0, double WindFromDeg = 0, double Turbulence = 0, double? WindFromRunwayDeg = null, bool Cloud = false) : ServerMessage;

/// <summary>
/// A new flight in the sim, with the student's own aircraft standing at this spot on the ground, engine stopped and everything off.
/// Whatever the flight before it had is gone, so it is asked for only on the student's own word. The connector applies its own limits and may refuse.
/// </summary>
public sealed record StartFlightMessage(double LatitudeDeg, double LongitudeDeg, double HeadingDegTrue) : ServerMessage;

/// <summary>The connector may refuse.</summary>
public sealed record FailSystemsMessage(IReadOnlyList<SimSystem> Systems) : ServerMessage;

public sealed record RepairSystemsMessage(IReadOnlyList<SimSystem> Systems) : ServerMessage;

/// <summary>
/// The complete list of systems a server can ask a connector to fail, in aircraft-neutral names that each connector
/// maps to its sim's. WindShear is a microburst, which sims treat as a failure rather than as weather.
/// </summary>
[JsonConverter(typeof(SimSystemConverter))]
public enum SimSystem
{
    Engine,
    EngineFire,
    FuelBlockage,
    MagnetoLeft,
    MagnetoRight,
    PitotTube,
    StaticPort,
    VacuumPump,
    Alternator,
    Battery,
    AirspeedIndicator,
    AttitudeIndicator,
    Altimeter,
    VerticalSpeedIndicator,
    HeadingIndicator,
    TurnCoordinator,
    Flaps,
    ElevatorTrim,
    Com1,
    WindShear,
}

/// <summary>Kebab case, as the syllabus and the API write every enum: StaticPort is "static-port".</summary>
public sealed class SimSystemConverter() : JsonStringEnumConverter<SimSystem>(JsonNamingPolicy.KebabCaseLower, allowIntegerValues: false);
