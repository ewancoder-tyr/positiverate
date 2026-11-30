using PositiveRate.Protocol;

namespace PositiveRate.Recording;

/// <summary>
/// The first line of a flight's telemetry file: what is needed to read the rest, however much later, and with nothing else at hand.
/// The samples after it carry everything else a replay shows: the aircraft's type, the weather, pauses, time acceleration, and the sim's replay mode.
/// </summary>
public sealed record RecordingHeader(int Format, int ProtocolVersion, string Source, string? Aircraft, DateTimeOffset StartedAt)
{
    /// <summary>Raised when the layout of the file changes. Telemetry fields themselves are only ever added, never renamed or given new units.</summary>
    public const int CurrentFormat = 1;

    /// <summary>The header of a flight that begins now, in the format and with the protocol of this program.</summary>
    /// <param name="source">What sent the telemetry, as the connector named itself.</param>
    /// <param name="aircraft">The aircraft as the sim named it when the flight was connected.</param>
    public static RecordingHeader Of(string source, string? aircraft, DateTimeOffset startedAt) =>
        new(CurrentFormat, ProtocolInfo.Version, source, aircraft, startedAt);
}
