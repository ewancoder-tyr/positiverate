using System.Text;
using System.Text.Json;
using PositiveRate.Protocol;
using Xunit;

namespace PositiveRate.Connector.Tests;

public class XPlaneTelemetryMapTests
{
    /// <summary>Fields that don't come from a dataref: the clocks, and the runway position worked out from airport data.</summary>
    private static readonly string[] FilledElsewhere =
    [
        nameof(TelemetrySample.WallTimeMs), nameof(TelemetrySample.SimTimeS), nameof(TelemetrySample.AirportIdent), nameof(TelemetrySample.RunwayName),
        nameof(TelemetrySample.CenterlineOffsetM), nameof(TelemetrySample.RunwayAlongM), nameof(TelemetrySample.HeightAboveRunwayFt),
        nameof(TelemetrySample.GlidepathDeg), nameof(TelemetrySample.RunwayLengthM),
        nameof(TelemetrySample.RunwayHeadingOffDeg), nameof(TelemetrySample.RunwayDriftKt), nameof(TelemetrySample.CrosswindKt), nameof(TelemetrySample.HeadwindKt),
        nameof(TelemetrySample.BankIntoWindDeg), nameof(TelemetrySample.RollIntoWindRatio), nameof(TelemetrySample.DownwindGearOnGround),
    ];

    private static readonly int[] GearOnGround = [1, 0, 1];
    private static readonly int[] Rpm = [2300];

    private static DatarefValues Values(params (string Name, int? Index, double Value)[] numbers)
    {
        var values = new DatarefValues();
        values.Set(XPlaneTelemetryMap.SimTime, 100);
        foreach (var (name, index, value) in numbers) values.Set(new Dataref(name, index), value);
        return values;
    }

    [Fact]
    public void Every_telemetry_field_is_filled_exactly_once()
    {
        var mapped = XPlaneTelemetryMap.Fields.Select(f => f.Field).ToList();
        var all = typeof(TelemetrySample).GetProperties().Select(p => p.Name).Where(n => n != "EqualityContract");

        Assert.Equal(mapped.Count, mapped.Distinct().Count());
        Assert.Empty(all.Except(mapped).Except(FilledElsewhere));
    }

    [Fact]
    public void The_stall_warning_also_comes_from_an_add_ons_own_horn()
    {
        const string Standard = "sim/flightmodel/failures/stallwarning", Rep = "simcoders/rep/stallwarning/on";

        Assert.Null(XPlaneTelemetryMap.Build(Values(), 0)!.StallWarning);
        Assert.False(XPlaneTelemetryMap.Build(Values((Standard, null, 0)), 0)!.StallWarning);
        Assert.True(XPlaneTelemetryMap.Build(Values((Standard, null, 0), (Rep, null, 1)), 0)!.StallWarning);
        Assert.True(XPlaneTelemetryMap.Build(Values((Standard, null, 1)), 0)!.StallWarning);
        // REP's horn sounds while its level is above zero, with both flags still at 0.
        Assert.True(XPlaneTelemetryMap.Build(Values((Standard, null, 0), (Rep, null, 0), ("simcoders/rep/stallwarning/level", null, 1)), 0)!.StallWarning);
    }

    [Fact]
    public void Only_an_aircraft_with_two_batteries_has_a_standby_battery()
    {
        const string Batteries = "sim/aircraft/electrical/num_batteries", On = "sim/cockpit2/electrical/battery_on";

        Assert.Null(XPlaneTelemetryMap.Build(Values((Batteries, null, 1), (On, 1, 1)), 0)!.StandbyBatteryOn);
        Assert.True(XPlaneTelemetryMap.Build(Values((Batteries, null, 2), (On, 1, 1)), 0)!.StandbyBatteryOn);
        Assert.False(XPlaneTelemetryMap.Build(Values((Batteries, null, 2), (On, 1, 0)), 0)!.StandbyBatteryOn);
    }

    [Fact]
    public void The_dimmers_leave_out_the_cabin_flood_lights()
    {
        const string Instruments = "sim/cockpit2/switches/instrument_brightness_ratio", Panel = "sim/cockpit2/switches/panel_brightness_ratio";

        var floodsOn = Values((Instruments, 0, 0), (Instruments, 1, 0), (Instruments, 2, 0), (Instruments, 3, 0), (Panel, 0, 0.75), (Panel, 1, 0.75), (Panel, 2, 0.75), (Panel, 3, 0));
        Assert.Equal(0, XPlaneTelemetryMap.Build(floodsOn, 0)!.DimmersHighestRatio);
        Assert.Equal(0.5, XPlaneTelemetryMap.Build(Values((Instruments, 0, 0), (Panel, 3, 0.5)), 0)!.DimmersHighestRatio);
    }

    [Fact]
    public void A_paused_sim_is_reported_once_a_second()
    {
        var paused = new TelemetrySample { WallTimeMs = 10_500, Paused = true };

        Assert.False(XPlaneSource.IsRepeatOfPause(paused, lastPausedMs: null));
        Assert.True(XPlaneSource.IsRepeatOfPause(paused, lastPausedMs: 10_000));
        Assert.False(XPlaneSource.IsRepeatOfPause(paused, lastPausedMs: 9_500));
        Assert.False(XPlaneSource.IsRepeatOfPause(paused with { Paused = false }, lastPausedMs: 10_400));
    }

    [Fact]
    public void Each_dataref_is_subscribed_once_with_every_element_that_is_used()
    {
        var names = XPlaneTelemetryMap.Subscriptions.Select(s => s.Name).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.Equal([0, 1, 2], XPlaneTelemetryMap.Subscriptions.Single(s => s.Name == "sim/flightmodel2/gear/on_ground").Indices!);
        Assert.Null(XPlaneTelemetryMap.Subscriptions.Single(s => s.Name == "sim/flightmodel/position/theta").Indices);
    }

    [Fact]
    public void Values_are_converted_to_the_telemetry_formats_fixed_units()
    {
        var sample = XPlaneTelemetryMap.Build(Values(
            ("sim/flightmodel/position/elevation", null, 1000),
            ("sim/flightmodel/position/groundspeed", null, 50),
            ("sim/flightmodel/failures/onground_any", null, 1),
            ("sim/operation/failures/rel_vacuum", null, 6),
            ("sim/operation/failures/rel_pitot", null, 3),
            ("sim/flightmodel/position/local_vz", null, 20),
            ("sim/weather/aircraft/qnh_pas", null, 101325),
            ("sim/flightmodel/engine/POINT_thrust", 0, 900),
            ("sim/flightmodel/engine/POINT_thrust", 1, 850),
            ("sim/time/sim_speed", null, 2)), wallTimeMs: 5)!;

        Assert.Equal(100, sample.SimTimeS);
        Assert.Equal(5, sample.WallTimeMs);
        Assert.Equal(3280.84, sample.AltitudeFtMsl!.Value, 2);
        Assert.Equal(97.19, sample.GroundSpeedKt!.Value, 2);
        Assert.True(sample.OnGround);
        Assert.True(sample.VacuumFailed);
        Assert.False(sample.PitotFailed);
        Assert.Equal(-20, sample.VelocityNorthMs);
        Assert.Equal(1013.25, sample.QnhHpa!.Value, 2);
        Assert.Equal(1750, sample.ThrustN);
        Assert.Equal(2, sample.SimRate);
        Assert.Null(sample.AirspeedKt);
    }

    [Fact]
    public void The_nearest_of_the_other_aircraft_is_reported()
    {
        var sample = XPlaneTelemetryMap.Build(Values(
            ("sim/cockpit2/tcas/indicators/tcas_num_acf", null, 3),
            ("sim/cockpit2/tcas/indicators/relative_distance_mtrs", 1, 9260),
            ("sim/cockpit2/tcas/indicators/relative_distance_mtrs", 2, 1852),
            ("sim/cockpit2/tcas/indicators/relative_altitude_mtrs", 2, 304.8),
            ("sim/cockpit2/tcas/indicators/relative_bearing_degs", 2, 45)), 0)!;

        Assert.Equal(2, sample.TrafficCount);
        Assert.Equal(1, sample.NearestTrafficNm!.Value, 3);
        Assert.Equal(1000, sample.NearestTrafficRelAltFt!.Value, 1);
        Assert.Equal(45, sample.NearestTrafficBearingDeg);
    }

    [Fact]
    public void Nothing_is_reported_before_x_plane_sends_its_clock() => Assert.Null(XPlaneTelemetryMap.Build(new DatarefValues(), 0));

    [Fact]
    public void An_update_from_x_plane_is_merged_into_the_latest_values()
    {
        using var http = new HttpClient();
        var source = new XPlaneSource("http://localhost:1", http);
        var subscribed = new Dictionary<long, (string Name, int[]? Indices)>
        {
            [1] = (XPlaneTelemetryMap.SimTime.Name, null),
            [2] = ("sim/flightmodel2/gear/on_ground", [0, 1, 2]),
            [3] = ("sim/cockpit2/engine/indicators/engine_speed_rpm", [0]),
            [4] = (XPlaneTelemetryMap.AircraftName.Name, null),
            [5] = ("sim/aircraft/view/acf_ICAO", null),
        };
        var values = new DatarefValues();
        string Bytes(string text) => Convert.ToBase64String(Encoding.UTF8.GetBytes(text + "\0\0"));
        var update = JsonSerializer.Serialize(new
        {
            type = "dataref_update_values",
            data = new Dictionary<string, object> { ["1"] = 42.5, ["2"] = GearOnGround, ["3"] = Rpm, ["4"] = Bytes("Cessna Skyhawk"), ["5"] = Bytes("C172"), ["99"] = 7 },
        });

        Assert.False(source.Merge("""{"type":"result","req_id":1,"success":true}""", subscribed, values));
        Assert.True(source.Merge(update, subscribed, values));
        var sample = XPlaneTelemetryMap.Build(values, 0)!;

        Assert.Equal(42.5, sample.SimTimeS);
        Assert.Equal((true, false, true), (sample.NoseGearOnGround, sample.LeftGearOnGround, sample.RightGearOnGround));
        Assert.Equal(2300, sample.EngineRpm);
        Assert.Equal("C172", sample.AircraftIcao);
        Assert.Equal("Cessna Skyhawk", source.Aircraft);
        Assert.Throws<InvalidOperationException>(() => source.Merge("""{"type":"result","success":false}""", subscribed, values));
    }
}
