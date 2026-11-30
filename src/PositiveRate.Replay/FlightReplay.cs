using PositiveRate.Protocol;

namespace PositiveRate.Replay;

/// <summary>One reading of one field. T is sim time in seconds.</summary>
public sealed record SeriesPoint(double T, double V);

/// <summary>One moment of a flight, holding only the fields asked for. T is sim time in seconds.</summary>
public sealed record ChartSample(double T, IReadOnlyDictionary<string, double?> Values);

/// <summary>
/// A stretch of flown telemetry as it is looked at afterwards: the path for the 3D replay, and any field over time for the charts.
/// Pure: it is given samples, reads no file, and keeps nothing.
/// </summary>
public sealed class FlightReplay(IReadOnlyList<TelemetrySample> flown)
{
    /// <summary>The replay keeps every second sample: five a second is smooth, and half the download.</summary>
    private const int PathEvery = 2;

    /// <summary>Samples without a position are left out.</summary>
    public IReadOnlyList<ReplaySample> Path() =>
        flown.Select(ReplaySample.From).OfType<ReplaySample>().Where((_, i) => i % PathEvery == 0).ToList();

    /// <summary>Only the fields the stretch has readings for.</summary>
    public IReadOnlyList<string> Fields() =>
        TelemetryField.All.Where(f => flown.Any(s => f.Read(s) is not null)).Select(f => f.Name).ToList();

    /// <summary>One field across the stretch, without the samples that have no reading of it. T counts from <paramref name="zeroS"/>.</summary>
    public IReadOnlyList<SeriesPoint> Series(TelemetryField field, double zeroS = 0) =>
        flown.Where(s => field.Read(s) is not null).Select(s => new SeriesPoint(s.SimTimeS - zeroS, field.Read(s)!.Value)).ToList();

    /// <summary>Every sample with the fields given, a field without a reading as null.</summary>
    public IReadOnlyList<ChartSample> Charts(IReadOnlyList<TelemetryField> fields) =>
        flown.Select(s => new ChartSample(s.SimTimeS, fields.ToDictionary(f => f.Name, f => f.Read(s)))).ToList();

    /// <summary>The part of the stretch between two sim times, both included, keeping one sample in <paramref name="keepEvery"/>. Nothing when it has no end.</summary>
    public FlightReplay Between(double fromS, double? untilS, int keepEvery = 1) =>
        new(flown.Where(s => s.SimTimeS >= fromS && s.SimTimeS <= untilS).Where((_, i) => i % keepEvery == 0).ToList());
}
