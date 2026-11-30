using PositiveRate.Protocol;

namespace PositiveRate.Connector;

/// <summary>
/// Places the aircraft for an exercise: in the air where it is, on final, on a left base leg, or lined up on the runway.
/// The only code that moves the aircraft, and it keeps every request within its own limits whatever the server asks.
/// </summary>
internal sealed class XPlanePositioner(XPlaneApi api, AirportDatabase? airports, RunwayTracker? runways)
{
    private const double FeetToMeters = 0.3048;
    private const double KnotsToMps = 0.514444;
    private const double MetersPerNm = 1852;

    // Limits on what a set-up may do, sized for light piston aircraft.
    private const double MinHeightFt = 500;
    private const double MaxHeightFt = 12000;
    private const double MinSpeedKt = 60;
    private const double MaxSpeedKt = 140;
    private const double MinPitchDeg = -10;
    private const double MaxPitchDeg = 15;
    private const double MinFinalNm = 0.5;
    private const double MaxFinalNm = 6;
    private const double DefaultFinalNm = 2;

    /// <summary>How far left of the extended centerline a left base leg is flown.</summary>
    private const double BaseOffsetM = 1100;
    private const double MaxAirportNm = 60;

    /// <summary>A 3° glidepath.</summary>
    private const double GlidepathTangent = 0.0524;

    /// <summary>Where the glidepath meets the runway, past the threshold, unless the set-up names its own aiming point.</summary>
    public const double AimPointM = 305;

    /// <summary>The nearest to the threshold an aiming point may be: a 3° path to it still crosses the threshold about 5 ft up.</summary>
    public const double MinAimPointM = 30;
    public const double MaxAimPointM = 600;
    private const double LinedUpPastThresholdM = 30;
    private const double WheelsAboveRunwayM = 0.4;

    /// <summary>
    /// How far the aircraft is lifted before it is moved sideways to an airport. Moved at its own height, it can end up inside rising ground
    /// for the moment of the move, which X-Plane takes as a crash: a reposition from the runway at 1,380 ft to final 1.5 NM out
    /// put it 16 ft underground for a second and a half, and REP set the engine on fire and seized it, damage that stayed until the aircraft was reloaded.
    /// </summary>
    private const double MoveClearanceM = 600;

    /// <summary>Indicated airspeed is about 2% below true airspeed for every thousand feet of altitude.</summary>
    private const double TrueAirspeedGainPerThousandFt = 0.02;

    /// <summary>On final the aircraft is given slightly more than the asked airspeed, which it loses while it settles.</summary>
    private const double FinalSpeedMargin = 1.03;

    /// <summary>X-Plane positions in local meters, so a move is made, read back, and corrected this many times.</summary>
    private const int PlacementPasses = 4;
    private static readonly TimeSpan PlacementSettle = TimeSpan.FromMilliseconds(200);

    /// <summary>How long a quick start is given before the student is told to start the engine.</summary>
    private const int EngineStartChecks = 12;
    private static readonly TimeSpan EngineStartCheck = TimeSpan.FromMilliseconds(250);
    /// <summary>
    /// Below this a piston engine isn't idling, whatever X-Plane's running flag says. REP with a failed engine reported
    /// "running" at 200 to 400 RPM after a quick start. A windmilling propeller in flight can still read higher.
    /// </summary>
    private const double MinRunningRpm = 450;
    private const string EngineStillOff = " The engine is not running and could not be started for you: start it yourself, and check the aircraft for damage if it won't.";

    private const string Latitude = "sim/flightmodel/position/latitude";
    private const string Longitude = "sim/flightmodel/position/longitude";
    private const string Elevation = "sim/flightmodel/position/elevation";
    private const string HeightAgl = "sim/flightmodel/position/y_agl";
    private const string Heading = "sim/flightmodel/position/psi";
    private const string LocalX = "sim/flightmodel/position/local_x";
    private const string LocalY = "sim/flightmodel/position/local_y";
    private const string LocalZ = "sim/flightmodel/position/local_z";
    private const string VelocityX = "sim/flightmodel/position/local_vx";
    private const string VelocityY = "sim/flightmodel/position/local_vy";
    private const string VelocityZ = "sim/flightmodel/position/local_vz";
    private const string Attitude = "sim/flightmodel/position/q";
    private const string RollRate = "sim/flightmodel/position/Prad";
    private const string PitchRate = "sim/flightmodel/position/Qrad";
    private const string YawRate = "sim/flightmodel/position/Rrad";
    private const string ElevatorTrim = "sim/cockpit2/controls/elevator_trim";
    private const string FlapLever = "sim/cockpit2/controls/flap_ratio";
    private const string ParkingBrake = "sim/cockpit2/controls/parking_brake_ratio";
    private const string EngineRunning = "sim/flightmodel/engine/ENGN_running";
    private const string EngineRpm = "sim/cockpit2/engine/indicators/engine_speed_rpm";
    private const string WindX = "sim/weather/aircraft/wind_now_x_msc";
    private const string WindZ = "sim/weather/aircraft/wind_now_z_msc";
    private const string QuickStart = "sim/operation/quick_start";

    /// <returns>A short description of where the aircraft was placed.</returns>
    public Task<string> SetUpFlightAsync(SetUpFlightMessage request, CancellationToken ct) =>
        request.Place switch
        {
            "final" or "base" or "runway" => AtAirportAsync(request, ct),
            "parked" => WhereItStandsAsync(ct),
            _ => InTheAirAsync(request, ct),
        };

    /// <summary>For an exercise on the ground: the aircraft isn't moved, and only a stopped engine is started.</summary>
    private async Task<string> WhereItStandsAsync(CancellationToken ct)
    {
        var engine = await StartEngineIfOffAsync(ct);
        return $"The aircraft was left where it stands.{(engine.Length == 0 ? " The engine is running." : engine)}";
    }

    private async Task<string> InTheAirAsync(SetUpFlightMessage request, CancellationToken ct)
    {
        var height = Math.Clamp(request.HeightAglFt, MinHeightFt, MaxHeightFt);
        var airspeed = Math.Clamp(request.AirspeedKt, MinSpeedKt, MaxSpeedKt);
        var pitch = Math.Clamp(request.PitchDeg, MinPitchDeg, MaxPitchDeg);

        var localY = await api.ReadAsync(LocalY, ct);
        var agl = await api.ReadAsync(HeightAgl, ct);
        var elevation = await api.ReadAsync(Elevation, ct);
        var heading = await api.ReadAsync(Heading, ct);

        var altitudeFt = (elevation - agl) / FeetToMeters + height;
        var trueSpeed = airspeed * KnotsToMps * (1 + TrueAirspeedGainPerThousandFt * altitudeFt / 1000);
        await api.WriteAsync(LocalY, localY - agl + height * FeetToMeters, ct);
        await SetMotionAsync(heading, pitch, trueSpeed, climbTangent: Math.Tan(double.DegreesToRadians(pitch)), ct);
        await ConfigureAsync(request, ct);
        var engine = await StartEngineIfOffAsync(ct);
        return $"In the air, {height:0} ft above the ground, {airspeed:0} kts.{engine}";
    }

    private async Task<string> AtAirportAsync(SetUpFlightMessage request, CancellationToken ct)
    {
        if (airports is null || runways is null || (airports.Count == 0 && !airports.IsLoading))
            throw new InvalidOperationException("The X-Plane folder isn't set, so runways aren't available. Set it in Profile.");

        await airports.AirportsAsync();
        var airport = airports.Nearest(await api.ReadAsync(Latitude, ct), await api.ReadAsync(Longitude, ct), MaxAirportNm)
            ?? throw new InvalidOperationException($"No airport within {MaxAirportNm:0} NM.");
        var (windX, windZ) = (await api.ReadAsync(WindX, ct), await api.ReadAsync(WindZ, ct));
        // A wind set across a runway of this airport is flown on that runway. Otherwise the runway most into the wind, and of parallels the one in use.
        var end = runways.WindAcross is { } across && across.Airport.Ident == airport.Ident
            ? across.End
            : runways.KeepingParallel(airport, airport.Ends.MaxBy(e => Headwind(e.HeadingTrue, windX, windZ))!);

        var inTheAir = request.Place is "final" or "base";
        var onBase = request.Place == "base";
        var distanceM = Math.Clamp(request.DistanceNm ?? DefaultFinalNm, MinFinalNm, MaxFinalNm) * MetersPerNm;
        var (latitude, longitude) = inTheAir
            ? AirportDatabase.Offset(end.Lat, end.Lon, (end.HeadingTrue + 180) % 360, distanceM)
            : AirportDatabase.Offset(end.Lat, end.Lon, end.HeadingTrue, LinedUpPastThresholdM);
        // Left traffic: the base leg is to the left of the extended centerline as seen on final, flown toward it.
        if (onBase) (latitude, longitude) = AirportDatabase.Offset(latitude, longitude, (end.HeadingTrue + 270) % 360, BaseOffsetM);
        var headingTrue = onBase ? (end.HeadingTrue + 90) % 360 : end.HeadingTrue;

        await StopAsync(ct);
        await api.WriteAsync(LocalY, await api.ReadAsync(LocalY, ct) + MoveClearanceM, ct);
        await MoveToAsync(latitude, longitude, ct);

        var localY = await api.ReadAsync(LocalY, ct);
        if (inTheAir)
        {
            // On base the glidepath height is taken for the way still to fly: the rest of the base leg, then final.
            var onGlidepathM = airport.ElevationFt * FeetToMeters + PathHeightM(distanceM + (onBase ? BaseOffsetM : 0), request.AimPointM);
            await api.WriteAsync(LocalY, localY - await api.ReadAsync(Elevation, ct) + onGlidepathM, ct);
        }
        else
        {
            await api.WriteAsync(LocalY, localY - await api.ReadAsync(HeightAgl, ct) + WheelsAboveRunwayM, ct);
        }

        var speed = inTheAir ? Math.Clamp(request.AirspeedKt, MinSpeedKt, MaxSpeedKt) * KnotsToMps * FinalSpeedMargin : 0;
        var pitch = inTheAir ? Math.Clamp(request.PitchDeg, MinPitchDeg, MaxPitchDeg) : 0;
        await SetMotionAsync(headingTrue, pitch, speed, climbTangent: inTheAir ? -GlidepathTangent : 0, ct);
        await ConfigureAsync(request, ct);
        await api.WriteAsync(ParkingBrake, 0, ct);

        runways.Lock(airport, end);
        var engine = await StartEngineIfOffAsync(ct);
        return request.Place switch
        {
            "final" => $"On final for runway {end.Name} at {airport.Ident} {airport.Name}, {distanceM / MetersPerNm:0.#} NM out.{engine}",
            "base" => $"On left base for runway {end.Name} at {airport.Ident} {airport.Name}, {distanceM / MetersPerNm:0.#} NM from the threshold.{engine}",
            _ => $"Lined up on runway {end.Name} at {airport.Ident} {airport.Name}.{engine}",
        };
    }

    /// <summary>
    /// Height of the 3° path above the runway, this far before the threshold along the way still to fly.
    /// An aiming point outside the limits is clamped.
    /// </summary>
    internal static double PathHeightM(double beforeThresholdM, double? aimPointM) =>
        (beforeThresholdM + Math.Clamp(aimPointM ?? AimPointM, MinAimPointM, MaxAimPointM)) * GlidepathTangent;

    /// <summary>Component of the wind against a heading. X-Plane's wind vector points where the air is going.</summary>
    private static double Headwind(double headingTrue, double windX, double windZ)
    {
        var h = double.DegreesToRadians(headingTrue);
        return -(windX * Math.Sin(h) - windZ * Math.Cos(h));
    }

    private async Task SetMotionAsync(double headingDeg, double pitchDeg, double speedMps, double climbTangent, CancellationToken ct)
    {
        var heading = double.DegreesToRadians(headingDeg);
        var horizontal = speedMps / Math.Sqrt(1 + climbTangent * climbTangent);
        // X-Plane's local axes: X east, Y up, Z south.
        await api.WriteAsync(VelocityX, horizontal * Math.Sin(heading), ct);
        await api.WriteAsync(VelocityY, horizontal * climbTangent, ct);
        await api.WriteAsync(VelocityZ, -horizontal * Math.Cos(heading), ct);
        await api.WriteAsync(Attitude, Quaternion(headingDeg, pitchDeg, 0), ct);
        await ZeroRatesAsync(ct);
    }

    private async Task ConfigureAsync(SetUpFlightMessage request, CancellationToken ct)
    {
        await api.WriteAsync(ElevatorTrim, Math.Clamp(request.ElevatorTrim, -1, 1), ct);
        await api.WriteAsync(FlapLever, Math.Clamp(request.FlapRatio, 0, 1), ct);
    }

    /// <summary>X-Plane's quick start. Aircraft that model their own engine, such as REP, can ignore it.</summary>
    /// <returns>Nothing when the engine runs, or a sentence for the student when it still doesn't.</returns>
    private async Task<string> StartEngineIfOffAsync(CancellationToken ct)
    {
        if (await EngineIsRunningAsync(ct)) return "";

        await api.RunCommandAsync(QuickStart, ct);
        // A quick start spins the propeller up at once, so the engine is only believed if it is still turning at the end.
        await Task.Delay(EngineStartChecks * EngineStartCheck, ct);
        return await EngineIsRunningAsync(ct) ? "" : EngineStillOff;
    }

    private async Task<bool> EngineIsRunningAsync(CancellationToken ct) =>
        await api.ReadAsync(EngineRunning, 0, ct) != 0 && await api.ReadAsync(EngineRpm, 0, ct) >= MinRunningRpm;

    private async Task StopAsync(CancellationToken ct)
    {
        await api.WriteAsync(VelocityX, 0, ct);
        await api.WriteAsync(VelocityY, 0, ct);
        await api.WriteAsync(VelocityZ, 0, ct);
        await ZeroRatesAsync(ct);
    }

    private async Task ZeroRatesAsync(CancellationToken ct)
    {
        await api.WriteAsync(RollRate, 0, ct);
        await api.WriteAsync(PitchRate, 0, ct);
        await api.WriteAsync(YawRate, 0, ct);
    }

    private async Task MoveToAsync(double latitude, double longitude, CancellationToken ct)
    {
        for (var pass = 0; pass < PlacementPasses; pass++)
        {
            var nowLatitude = await api.ReadAsync(Latitude, ct);
            var nowLongitude = await api.ReadAsync(Longitude, ct);
            var east = AirportDatabase.DistanceM(nowLatitude, nowLongitude, nowLatitude, longitude) * Math.Sign(longitude - nowLongitude);
            var north = AirportDatabase.DistanceM(nowLatitude, nowLongitude, latitude, nowLongitude) * Math.Sign(latitude - nowLatitude);
            await api.WriteAsync(LocalX, await api.ReadAsync(LocalX, ct) + east, ct);
            await api.WriteAsync(LocalZ, await api.ReadAsync(LocalZ, ct) - north, ct);
            await StopAsync(ct);
            await Task.Delay(PlacementSettle, ct);
        }
    }

    private static double[] Quaternion(double headingDeg, double pitchDeg, double rollDeg)
    {
        var psi = double.DegreesToRadians(headingDeg) / 2;
        var theta = double.DegreesToRadians(pitchDeg) / 2;
        var phi = double.DegreesToRadians(rollDeg) / 2;
        return
        [
            Math.Cos(psi) * Math.Cos(theta) * Math.Cos(phi) + Math.Sin(psi) * Math.Sin(theta) * Math.Sin(phi),
            Math.Cos(psi) * Math.Cos(theta) * Math.Sin(phi) - Math.Sin(psi) * Math.Sin(theta) * Math.Cos(phi),
            Math.Cos(psi) * Math.Sin(theta) * Math.Cos(phi) + Math.Sin(psi) * Math.Cos(theta) * Math.Sin(phi),
            -Math.Cos(psi) * Math.Sin(theta) * Math.Sin(phi) + Math.Sin(psi) * Math.Cos(theta) * Math.Cos(phi),
        ];
    }
}
