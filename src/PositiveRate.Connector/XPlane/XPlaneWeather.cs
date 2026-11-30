using PositiveRate.Protocol;

namespace PositiveRate.Connector;

/// <summary>
/// Sets the weather around the aircraft: X-Plane's Clear preset, then the same wind and rough air at every altitude.
/// The only code that changes the weather. It changes nothing else, and keeps every request within its own limits whatever the server asks.
/// Pressure and temperature are kept as they were, so the altimeter setting doesn't jump.
/// </summary>
internal sealed class XPlaneWeather(XPlaneApi api, RunwayTracker? runways = null)
{
    private const double KnotsToMps = 0.514444;

    // Limits on what may be asked for, sized for training in light aircraft.
    private const double MaxWindKt = 35;

    /// <summary>
    /// X-Plane's scale runs 0 to 10, and it is steep: measured in the REP C172, 0.5 of 10 already threw the load between 0.4 and 1.6 G,
    /// and 1 of 10 between -0.2 and 2.6 G. Anything above 2 of 10 is beyond what a lesson should ask of a light aircraft.
    /// </summary>
    private const double MaxTurbulence = 0.2;
    private const double XPlaneTurbulenceScale = 10;
    private const double ClearVisibilitySm = 30;

    /// <summary>X-Plane keeps wind, turbulence, and shear for thirteen altitudes.</summary>
    private const int Layers = 13;

    /// <summary>The weather stops changing on its own. Any value other than 7 also takes X-Plane off real-world weather.</summary>
    private const int ChangeModeStatic = 3;
    private const int PresetClear = 0;

    /// <summary>X-Plane says which system controls the weather: 1 is real-world weather.</summary>
    private const int SourceRealWeather = 1;
    private static readonly TimeSpan Settle = TimeSpan.FromSeconds(1);
    private const int Attempts = 3;
    private const double HeldWithin = 0.2;

    private const string ChangeMode = "sim/weather/region/change_mode";
    private const string Preset = "sim/weather/region/weather_preset";
    private const string Source = "sim/weather/region/weather_source";
    private const string UpdateNow = "sim/weather/region/update_immediately";
    private const string WindSpeed = "sim/weather/region/wind_speed_msc";
    private const string WindDirection = "sim/weather/region/wind_direction_degt";
    private const string ShearSpeed = "sim/weather/region/shear_speed_msc";
    private const string Turbulence = "sim/weather/region/turbulence";
    private const string Thermals = "sim/weather/region/thermal_rate_ms";
    private const string Variability = "sim/weather/region/variability_pct";
    private const string Rain = "sim/weather/region/rain_percent";
    private const string Visibility = "sim/weather/region/visibility_reported_sm";
    private const string SeaLevelPressure = "sim/weather/region/sealevel_pressure_pas";
    private const string SeaLevelTemperature = "sim/weather/region/sealevel_temperature_c";

    /// <returns>A short description of the weather that was set.</returns>
    public async Task<string> SetAsync(SetWeatherMessage request, CancellationToken ct)
    {
        var windKt = Math.Clamp(request.WindKt, 0, MaxWindKt);
        var runway = request.WindFromRunwayDeg is null ? null : runways?.InUse?.End
            ?? throw new InvalidOperationException("This wind is set across a runway, and no runway is near. Set the weather again at an airport, with the X-Plane folder set in Profile.");
        // North is written 360, as a wind is reported.
        var windFrom = (((runway?.HeadingTrue + request.WindFromRunwayDeg ?? request.WindFromDeg) % 360) + 360) % 360 is var from && from < 0.5 ? 360 : from;
        // Placing the aircraft keeps to the runway a wind was set across, and chooses by the wind again once one is set by its true direction.
        if (runways is not null) runways.WindAcross = runway is null ? null : runways.InUse;
        var turbulence = Math.Clamp(request.Turbulence, 0, MaxTurbulence);

        // The preset puts pressure and temperature back to standard, so what the student had is kept and written again.
        var wasReal = (int)await api.ReadAsync(Source, ct) == SourceRealWeather;
        var pressure = await api.ReadAsync(SeaLevelPressure, ct);
        var temperature = await api.ReadAsync(SeaLevelTemperature, ct);

        await api.WriteAsync(ChangeMode, ChangeModeStatic, ct);
        await api.WriteAsync(Preset, PresetClear, ct);

        // X-Plane applies a preset a moment after it is asked for, over anything written meanwhile:
        // so the rest is written once it has settled, and written again if it didn't hold.
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            await Task.Delay(Settle, ct);
            await api.WriteAsync(WindSpeed, EveryLayer(windKt * KnotsToMps), ct);
            await api.WriteAsync(WindDirection, EveryLayer(windFrom), ct);
            await api.WriteAsync(ShearSpeed, EveryLayer(0), ct);
            await api.WriteAsync(Turbulence, EveryLayer(turbulence * XPlaneTurbulenceScale), ct);
            await api.WriteAsync(Thermals, 0, ct);
            await api.WriteAsync(Variability, 0, ct);
            await api.WriteAsync(Rain, 0, ct);
            await api.WriteAsync(Visibility, ClearVisibilitySm, ct);
            await api.WriteAsync(SeaLevelPressure, pressure, ct);
            await api.WriteAsync(SeaLevelTemperature, temperature, ct);
            await api.WriteAsync(UpdateNow, 1, ct);

            await Task.Delay(Settle, ct);
            if (await HeldAsync(windKt, turbulence, ct)) return Describe(windKt, windFrom, turbulence, wasReal, runway, request.WindFromRunwayDeg);
        }

        if ((int)await api.ReadAsync(Source, ct) == SourceRealWeather)
            throw new InvalidOperationException("X-Plane is still on real-world weather. Switch it to manual weather in X-Plane's weather settings, then try again.");

        throw new InvalidOperationException("X-Plane did not keep the weather it was given. Set it in X-Plane's weather settings.");
    }

    /// <summary>Whether X-Plane now has the wind and rough air that were written, at the lowest layer, and is off real-world weather.</summary>
    private async Task<bool> HeldAsync(double windKt, double turbulence, CancellationToken ct) =>
        (int)await api.ReadAsync(Source, ct) != SourceRealWeather
        && Math.Abs(await api.ReadAsync(WindSpeed, 0, ct) - windKt * KnotsToMps) < HeldWithin
        && Math.Abs(await api.ReadAsync(Turbulence, 0, ct) - turbulence * XPlaneTurbulenceScale) < HeldWithin;

    private static double[] EveryLayer(double value) => Enumerable.Repeat(value, Layers).ToArray();

    private static string Describe(double windKt, double windFrom, double turbulence, bool wasReal, RunwayEnd? runway, double? fromRunwayDeg)
    {
        var across = runway is null ? "" : $" ({Side(fromRunwayDeg ?? 0)} on runway {runway.Name})";
        var wind = windKt < 0.5 ? "calm wind" : $"wind from {windFrom:000}° true at {windKt:0} kts{across}";
        var air = turbulence <= 0 ? "smooth air" : "turbulence";
        return $"Weather set: clear sky, {wind}, {air}.{(wasReal ? " X-Plane is no longer on real-world weather." : "")}";
    }

    private static string Side(double fromRunwayDeg) => (((fromRunwayDeg % 360) + 360) % 360) switch
    {
        < 20 or > 340 => "on the nose",
        < 160 => "from the right",
        <= 200 => "on the tail",
        _ => "from the left",
    };
}
