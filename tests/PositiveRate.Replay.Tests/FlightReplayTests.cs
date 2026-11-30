using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Replay.Tests;

/// <summary>A stretch of telemetry as the replay and the charts are given it. No school, no recording of an exercise: only samples.</summary>
public class FlightReplayTests
{
    private static TelemetrySample At(double t, double? airspeed = 100, bool placed = true) => new()
    {
        SimTimeS = t, AirspeedKt = airspeed, PitchDeg = 2,
        LatitudeDeg = placed ? 38 + t / 1000 : null, LongitudeDeg = placed ? -123 : null, AltitudeFtMsl = placed ? 3000 + t : null,
        WindVectorXMs = 4, ElevatorDeg = -1.5,
    };

    private static readonly TelemetryField Airspeed = TelemetryField.Get("airspeedKt");
    private static readonly TelemetryField Pitch = TelemetryField.Get("pitchDeg");

    [Fact]
    public void The_path_keeps_every_second_sample_that_has_a_position()
    {
        var replay = new FlightReplay([At(1), At(2, placed: false), At(3), At(4), At(5), At(6)]);

        var path = replay.Path();

        // The one without a position is dropped first, then every second of the rest is kept.
        Assert.Equal([1, 4, 6], path.Select(p => p.SimTimeS));
        Assert.Equal(38.001, path[0].LatitudeDeg);
        Assert.Equal(3004, path[1].AltitudeFtMsl);
        Assert.Equal(4, path[0].WindVectorXMs);
        Assert.Equal(-1.5, path[0].ElevatorDeg);
    }

    [Fact]
    public void A_series_is_one_field_over_time_without_the_samples_that_lack_it()
    {
        var replay = new FlightReplay([At(1, 90), At(2, null), At(3, 95)]);

        Assert.Equal([new SeriesPoint(1, 90), new SeriesPoint(3, 95)], replay.Series(Airspeed));
        Assert.Equal([new SeriesPoint(-9, 90), new SeriesPoint(-7, 95)], replay.Series(Airspeed, zeroS: 10));
    }

    [Fact]
    public void The_fields_are_the_ones_any_sample_has_a_reading_of()
    {
        var fields = new FlightReplay([At(1, null), At(2, 90)]).Fields();

        Assert.Contains("airspeedKt", fields);
        Assert.Contains("pitchDeg", fields);
        Assert.DoesNotContain("bankDeg", fields);
        Assert.Empty(new FlightReplay([]).Fields());
    }

    [Fact]
    public void Charts_hold_the_fields_asked_for_at_every_sample_with_a_missing_reading_as_null()
    {
        var charts = new FlightReplay([At(1, 90), At(2, null)]).Charts([Airspeed, Pitch]);

        Assert.Equal([1, 2], charts.Select(c => c.T));
        Assert.Equal(90, charts[0].Values["airspeedKt"]);
        Assert.Null(charts[1].Values["airspeedKt"]);
        Assert.Equal(2, charts[1].Values["pitchDeg"]);
    }

    [Fact]
    public void A_part_of_it_is_cut_between_two_times_and_thinned()
    {
        var replay = new FlightReplay([.. Enumerable.Range(1, 20).Select(t => At(t, 100 + t))]);

        Assert.Equal([5, 6, 7, 8], replay.Between(5, 8).Series(Airspeed).Select(p => p.T));
        Assert.Equal([5, 10, 15], replay.Between(5, 17, keepEvery: 5).Series(Airspeed).Select(p => p.T));
        // A stretch that never ended has nothing to show.
        Assert.Empty(replay.Between(5, null).Series(Airspeed));
    }
}
