using System.Linq.Expressions;
using System.Reflection;
using PositiveRate.Protocol;

namespace PositiveRate.Connector;

/// <summary>One X-Plane dataref, or one element of an array dataref.</summary>
internal readonly record struct Dataref(string Name, int? Index = null)
{
    public string Key => Index is { } i ? $"{Name}[{i}]" : Name;
}

/// <summary>The latest value of every subscribed dataref. X-Plane only sends what changed, so values are kept between updates.</summary>
internal sealed class DatarefValues
{
    private readonly Dictionary<string, double> _numbers = [];
    private readonly Dictionary<string, string> _texts = [];

    public double? Number(Dataref dataref) => _numbers.TryGetValue(dataref.Key, out var value) ? value : null;

    public string? Text(Dataref dataref) => _texts.GetValueOrDefault(dataref.Key);

    public void Set(Dataref dataref, double value) => _numbers[dataref.Key] = value;

    public void Set(Dataref dataref, string value) => _texts[dataref.Key] = value;
}

internal sealed record FieldSource(string Field, IReadOnlyList<Dataref> Datarefs, bool IsText, Action<TelemetrySample, DatarefValues> Fill);

/// <summary>
/// The translation from X-Plane's datarefs to our telemetry format, one line per field.
/// The subscription sent to X-Plane is derived from it, so a field is added in one place.
/// A dataref an aircraft or X-Plane version doesn't have leaves its field unknown.
/// </summary>
internal static class XPlaneTelemetryMap
{
    private const double MetersToFeet = 3.28084;
    private const double MpsToKnots = 1.94384;
    private const double MetersPerNm = 1852;

    /// <summary>X-Plane failure modes: 0 always works, 1 to 5 fail on a trigger, 6 is failed now.</summary>
    private const double FailedNow = 6;

    /// <summary>X-Plane's traffic list holds our own aircraft in slot 0 and up to this many others.</summary>
    private const int TrafficSlots = 31;
    private const int MaxEngines = 8;
    private const int GearLegs = 3;

    private static readonly Dataref Batteries = new("sim/aircraft/electrical/num_batteries");
    private static readonly Dataref StandbyBattery = new("sim/cockpit2/electrical/battery_on", 1);

    /// <summary>
    /// The Cessna 172's panel dimmers, steam and G1000 alike, REP's included: panel, radio, pedestal, and standby instruments, and the glareshield.
    /// The first three panel brightness elements are the cabin's flood lights on the overhead, which are not the panel's.
    /// </summary>
    private static readonly Dataref[] Dimmers =
        [.. Elements("sim/cockpit2/switches/instrument_brightness_ratio", 4), new("sim/cockpit2/switches/panel_brightness_ratio", 3)];

    public static readonly Dataref SimTime = new("sim/time/total_running_time_sec");
    public static readonly Dataref AircraftName = new("sim/aircraft/view/acf_ui_name");

    /// <summary>Without these there is no flight to report: X-Plane is still at its menu.</summary>
    public static readonly IReadOnlyList<string> Required = [SimTime.Name, "sim/flightmodel/position/indicated_airspeed", "sim/flightmodel/position/theta"];

    public static readonly IReadOnlyList<FieldSource> Fields =
    [
        Number(s => s.LatitudeDeg, "sim/flightmodel/position/latitude"),
        Number(s => s.LongitudeDeg, "sim/flightmodel/position/longitude"),
        Number(s => s.AltitudeFtMsl, "sim/flightmodel/position/elevation", scale: MetersToFeet),
        Number(s => s.HeightFtAgl, "sim/flightmodel/position/y_agl", scale: MetersToFeet),
        Number(s => s.AirspeedKt, "sim/flightmodel/position/indicated_airspeed"),
        Number(s => s.GroundSpeedKt, "sim/flightmodel/position/groundspeed", scale: MpsToKnots),
        Number(s => s.VerticalSpeedFpm, "sim/flightmodel/position/vh_ind_fpm"),
        Number(s => s.PitchDeg, "sim/flightmodel/position/theta"),
        Number(s => s.BankDeg, "sim/flightmodel/position/phi"),
        Number(s => s.HeadingDegTrue, "sim/flightmodel/position/psi"),
        Number(s => s.LoadFactorG, "sim/flightmodel/forces/g_nrml"),
        Number(s => s.SlipDeg, "sim/cockpit2/gauges/indicators/slip_deg"),
        Flag(s => s.OnGround, "sim/flightmodel/failures/onground_any"),
        Flag(s => s.Paused, "sim/time/paused"),
        Number(s => s.ThrottleRatio, "sim/cockpit2/engine/actuators/throttle_ratio_all"),
        Number(s => s.FlapRatio, "sim/cockpit2/controls/flap_handle_deploy_ratio"),
        Number(s => s.ElevatorTrimRatio, "sim/cockpit2/controls/elevator_trim"),
        Number(s => s.YokePitchRatio, "sim/cockpit2/controls/yoke_pitch_ratio"),
        Number(s => s.EngineRpm, "sim/cockpit2/engine/indicators/engine_speed_rpm", index: 0),
        Number(s => s.AlphaDeg, "sim/flightmodel/position/alpha"),
        Number(s => s.BetaDeg, "sim/flightmodel/position/beta"),
        Number(s => s.RollRateDegS, "sim/flightmodel/position/P"),
        Number(s => s.PitchRateDegS, "sim/flightmodel/position/Q"),
        Number(s => s.YawRateDegS, "sim/flightmodel/position/R"),
        Number(s => s.HeadingDegMag, "sim/flightmodel/position/mag_psi"),
        Number(s => s.TrackDegTrue, "sim/flightmodel/position/hpath"),
        Number(s => s.TrueAirspeedKt, "sim/flightmodel/position/true_airspeed", scale: MpsToKnots),
        Number(s => s.LoadAxialG, "sim/flightmodel/forces/g_axil"),
        Number(s => s.LoadSideG, "sim/flightmodel/forces/g_side"),
        Flag(s => s.NoseGearOnGround, "sim/flightmodel2/gear/on_ground", index: 0),
        Flag(s => s.LeftGearOnGround, "sim/flightmodel2/gear/on_ground", index: 1),
        Flag(s => s.RightGearOnGround, "sim/flightmodel2/gear/on_ground", index: 2),
        Number(s => s.IndicatedAltitudeFt, "sim/cockpit2/gauges/indicators/altitude_ft_pilot"),
        Number(s => s.IndicatedVerticalSpeedFpm, "sim/cockpit2/gauges/indicators/vvi_fpm_pilot"),
        Number(s => s.DirectionalGyroDegMag, "sim/cockpit2/gauges/indicators/heading_vacuum_deg_mag_pilot"),
        Number(s => s.AltimeterSettingInHg, "sim/cockpit2/gauges/actuators/barometer_setting_in_hg_pilot"),
        Number(s => s.YokeRollRatio, "sim/cockpit2/controls/yoke_roll_ratio"),
        Number(s => s.RudderPedalRatio, "sim/cockpit2/controls/yoke_heading_ratio"),
        Number(s => s.ElevatorDeg, "sim/flightmodel2/wing/elevator1_deg", index: 0),
        Number(s => s.AileronDeg, "sim/flightmodel2/wing/aileron1_deg", index: 0),
        Number(s => s.RudderDeg, "sim/flightmodel2/wing/rudder1_deg", index: 0),
        Number(s => s.LeftBrakeRatio, "sim/cockpit2/controls/left_brake_ratio"),
        Number(s => s.RightBrakeRatio, "sim/cockpit2/controls/right_brake_ratio"),
        Number(s => s.ParkingBrakeRatio, "sim/cockpit2/controls/parking_brake_ratio"),
        Number(s => s.FlapDeployedRatio, "sim/flightmodel2/controls/flap1_deploy_ratio"),
        Number(s => s.AileronTrimRatio, "sim/cockpit2/controls/aileron_trim"),
        Number(s => s.RudderTrimRatio, "sim/cockpit2/controls/rudder_trim"),
        Number(s => s.MixtureRatio, "sim/cockpit2/engine/actuators/mixture_ratio_all"),
        Number(s => s.CarbHeatRatio, "sim/cockpit2/engine/actuators/carb_heat_ratio", index: 0),
        Whole(s => s.IgnitionKey, "sim/cockpit2/engine/actuators/ignition_key", index: 0),
        Flag(s => s.EngineRunning, "sim/flightmodel/engine/ENGN_running", index: 0),
        Number(s => s.ManifoldInHg, "sim/cockpit2/engine/indicators/MPR_in_hg", index: 0),
        Number(s => s.OilPressurePsi, "sim/cockpit2/engine/indicators/oil_pressure_psi", index: 0),
        Number(s => s.OilTempGaugeUnits, "sim/cockpit2/engine/indicators/oil_temperature_deg_C", index: 0),
        Number(s => s.ChtGaugeUnits, "sim/cockpit2/engine/indicators/CHT_deg_C", index: 0),
        Number(s => s.EgtGaugeUnits, "sim/cockpit2/engine/indicators/EGT_deg_C", index: 0),
        Number(s => s.FuelFlowKgS, "sim/cockpit2/engine/indicators/fuel_flow_kg_sec", index: 0),
        Whole(s => s.FuelSelector, "sim/cockpit2/fuel/fuel_tank_selector"),
        Number(s => s.FuelLeftKg, "sim/cockpit2/fuel/fuel_quantity", index: 0),
        Number(s => s.FuelRightKg, "sim/cockpit2/fuel/fuel_quantity", index: 1),
        Number(s => s.TotalWeightKg, "sim/flightmodel/weight/m_total"),
        Number(s => s.LiftN, "sim/flightmodel/forces/lift_path_axis"),
        Number(s => s.DragN, "sim/flightmodel/forces/drag_path_axis"),
        Number(s => s.SideForceN, "sim/flightmodel/forces/side_path_axis"),
        Number(s => s.DynamicPressurePa, "sim/flightmodel/misc/Qstatic"),
        Number(s => s.LiftCoefficient, "sim/flightmodel/misc/cl_overall"),
        Number(s => s.DragCoefficient, "sim/flightmodel/misc/cd_overall"),
        Number(s => s.AirDensityKgM3, "sim/weather/rho"),
        Number(s => s.PressureAltitudeFt, "sim/flightmodel2/position/pressure_altitude"),
        Number(s => s.Mach, "sim/flightmodel/misc/machno"),
        Number(s => s.FlightPathDeg, "sim/flightmodel/position/vpath"),
        Number(s => s.PitchMomentNm, "sim/flightmodel/forces/M_aero"),
        Number(s => s.RollMomentNm, "sim/flightmodel/forces/L_aero"),
        Number(s => s.YawMomentNm, "sim/flightmodel/forces/N_aero"),
        Number(s => s.StallWarningRatio, "sim/cockpit2/annunciators/stall_warning_ratio"),
        Number(s => s.VelocityEastMs, "sim/flightmodel/position/local_vx"),
        Number(s => s.VelocityUpMs, "sim/flightmodel/position/local_vy"),
        Number(s => s.VelocityNorthMs, "sim/flightmodel/position/local_vz", scale: -1),
        Number(s => s.AccelEastMs2, "sim/flightmodel/position/local_ax"),
        Number(s => s.AccelUpMs2, "sim/flightmodel/position/local_ay"),
        Number(s => s.AccelNorthMs2, "sim/flightmodel/position/local_az", scale: -1),
        Number(s => s.MagneticVariationDeg, "sim/flightmodel/position/magnetic_variation"),
        Number(s => s.AirspeedIndicatorKt, "sim/cockpit2/gauges/indicators/airspeed_kts_pilot"),
        Number(s => s.AttitudeIndicatorPitchDeg, "sim/cockpit2/gauges/indicators/pitch_vacuum_deg_pilot"),
        Number(s => s.AttitudeIndicatorBankDeg, "sim/cockpit2/gauges/indicators/roll_vacuum_deg_pilot"),
        Number(s => s.CompassHeadingDeg, "sim/cockpit2/gauges/indicators/compass_heading_deg_mag"),
        Number(s => s.AoaIndicatorDeg, "sim/cockpit2/gauges/indicators/AoA_pilot"),
        Number(s => s.SuctionInHg, "sim/cockpit2/gauges/indicators/suction_1_ratio"),
        Number(s => s.RadioAltitudeFt, "sim/cockpit2/gauges/indicators/radio_altimeter_height_ft_pilot"),
        Number(s => s.BusVolts, "sim/cockpit2/electrical/bus_volts", index: 0),
        Number(s => s.BatteryAmps, "sim/cockpit2/electrical/battery_amps", index: 0),
        Number(s => s.GeneratorAmps, "sim/cockpit2/electrical/generator_amps", index: 0),
        Flag(s => s.LowVoltage, "sim/cockpit2/annunciators/low_voltage"),
        Whole(s => s.EngineCount, "sim/aircraft/engine/acf_num_engines"),
        Number(s => s.EnginePowerW, "sim/cockpit2/engine/indicators/power_watts", index: 0),
        Number(s => s.EngineTorqueNm, "sim/cockpit2/engine/indicators/torque_n_mtr", index: 0),
        Number(s => s.PropRpm, "sim/cockpit2/engine/indicators/prop_speed_rpm", index: 0),
        Number(s => s.PropLeverRatio, "sim/cockpit2/engine/actuators/prop_ratio_all"),
        Number(s => s.FuelPressurePsi, "sim/cockpit2/engine/indicators/fuel_pressure_psi", index: 0),
        Number(s => s.CarbIceRatio, "sim/flightmodel/engine/ENGN_crbice", index: 0),
        Number(s => s.CarbTempC, "sim/cockpit2/engine/indicators/carburetor_temperature_C", index: 0),
        Number(s => s.CowlFlapRatio, "sim/cockpit2/engine/actuators/cowl_flap_ratio", index: 0),
        Flag(s => s.FuelPumpOn, "sim/cockpit2/engine/actuators/fuel_pump_on", index: 0),
        Flag(s => s.PrimerOn, "sim/cockpit2/engine/actuators/primer_on", index: 0),
        Flag(s => s.StarterEngaged, "sim/cockpit2/engine/actuators/starter_hit", index: 0),
        Number(s => s.N1Percent, "sim/cockpit2/engine/indicators/N1_percent", index: 0),
        Number(s => s.N1Percent2, "sim/cockpit2/engine/indicators/N1_percent", index: 1),
        Number(s => s.N2Percent, "sim/cockpit2/engine/indicators/N2_percent", index: 0),
        Number(s => s.N2Percent2, "sim/cockpit2/engine/indicators/N2_percent", index: 1),
        Number(s => s.IttC, "sim/cockpit2/engine/indicators/ITT_deg_C", index: 0),
        Number(s => s.IttC2, "sim/cockpit2/engine/indicators/ITT_deg_C", index: 1),
        Flag(s => s.GearHandleDown, "sim/cockpit2/controls/gear_handle_down"),
        Flag(s => s.GearWarning, "sim/cockpit2/annunciators/gear_warning"),
        Number(s => s.SpeedbrakeRatio, "sim/flightmodel2/controls/speedbrake_ratio"),
        Number(s => s.CabinAltitudeFt, "sim/cockpit2/pressurization/indicators/cabin_altitude_ft"),
        Flag(s => s.MasterWarning, "sim/cockpit2/annunciators/master_warning"),
        Flag(s => s.MasterCaution, "sim/cockpit2/annunciators/master_caution"),
        Number(s => s.DoorOpenRatio, "sim/flightmodel2/misc/door_open_ratio", index: 0),
        Flag(s => s.NosewheelSteeringOn, "sim/cockpit2/controls/nosewheel_steer_on"),
        Number(s => s.PitotIceRatio, "sim/flightmodel/failures/pitot_ice"),
        Number(s => s.AirframeIceRatio, "sim/flightmodel/failures/frm_ice"),
        Number(s => s.InletIceRatio, "sim/flightmodel/failures/inlet_ice"),
        Flag(s => s.RandomFailuresEnabled, "sim/operation/failures/enable_random_failures"),
        Failed(s => s.EngineFailed, "sim/operation/failures/rel_engfai0"),
        Failed(s => s.EngineFire, "sim/operation/failures/rel_engfir0"),
        Failed(s => s.EngineSeized, "sim/operation/failures/rel_seize_0"),
        Failed(s => s.FuelBlocked, "sim/operation/failures/rel_fuel_block0"),
        Failed(s => s.MagnetoLeftFailed, "sim/operation/failures/rel_magLFT0"),
        Failed(s => s.MagnetoRightFailed, "sim/operation/failures/rel_magRGT0"),
        Failed(s => s.PitotFailed, "sim/operation/failures/rel_pitot"),
        Failed(s => s.StaticFailed, "sim/operation/failures/rel_static"),
        Failed(s => s.PitotHeatFailed, "sim/operation/failures/rel_ice_pitot_heat1"),
        Failed(s => s.VacuumFailed, "sim/operation/failures/rel_vacuum"),
        Failed(s => s.AlternatorFailed, "sim/operation/failures/rel_genera0"),
        Failed(s => s.BatteryFailed, "sim/operation/failures/rel_batter0"),
        Failed(s => s.ElectricalFailed, "sim/operation/failures/rel_esys"),
        Failed(s => s.AirspeedIndicatorFailed, "sim/operation/failures/rel_ss_asi"),
        Failed(s => s.AttitudeIndicatorFailed, "sim/operation/failures/rel_ss_ahz"),
        Failed(s => s.AltimeterFailed, "sim/operation/failures/rel_ss_alt"),
        Failed(s => s.VsiFailed, "sim/operation/failures/rel_ss_vvi"),
        Failed(s => s.HeadingIndicatorFailed, "sim/operation/failures/rel_ss_dgy"),
        Failed(s => s.TurnCoordinatorFailed, "sim/operation/failures/rel_ss_tsi"),
        Failed(s => s.StallWarningFailed, "sim/operation/failures/rel_stall_warn"),
        Failed(s => s.FlapsFailed, "sim/operation/failures/rel_flap_act"),
        Failed(s => s.ElevatorTrimFailed, "sim/operation/failures/rel_trim_elv"),
        Failed(s => s.ElevatorTrimRunaway, "sim/operation/failures/rel_elv_trim_run"),
        Failed(s => s.Com1Failed, "sim/operation/failures/rel_com1"),
        Failed(s => s.Nav1Failed, "sim/operation/failures/rel_nav1"),
        Failed(s => s.TransponderFailed, "sim/operation/failures/rel_xpndr"),
        Number(s => s.Nav1CdiDots, "sim/cockpit2/radios/indicators/nav1_hdef_dots_pilot"),
        Number(s => s.Nav1GlideslopeDots, "sim/cockpit2/radios/indicators/nav1_vdef_dots_pilot"),
        Whole(s => s.Nav1ToFrom, "sim/cockpit2/radios/indicators/nav1_flag_from_to_pilot"),
        Number(s => s.Nav1ObsDeg, "sim/cockpit2/radios/actuators/nav1_obs_deg_mag_pilot"),
        Number(s => s.Nav1DmeNm, "sim/cockpit2/radios/indicators/nav1_dme_distance_nm"),
        Number(s => s.Nav1BearingDeg, "sim/cockpit2/radios/indicators/nav1_bearing_deg_mag"),
        Whole(s => s.AdfFrequencyKhz, "sim/cockpit2/radios/actuators/adf1_frequency_hz"),
        Number(s => s.AdfRelativeBearingDeg, "sim/cockpit2/radios/indicators/adf1_relative_bearing_deg"),
        Number(s => s.GpsDistanceNm, "sim/cockpit2/radios/indicators/gps_dme_distance_nm"),
        Number(s => s.GpsBearingDeg, "sim/cockpit2/radios/indicators/gps_bearing_deg_mag"),
        Number(s => s.GpsCdiDots, "sim/cockpit2/radios/indicators/gps_hdef_dots_pilot"),
        // The cockpit2 family has no vertical deflection for the GPS: this older one is the only one there is.
        Number(s => s.GpsGlidepathDots, "sim/cockpit/radios/gps_vdef_dot"),
        Flag(s => s.OuterMarker, "sim/cockpit2/radios/indicators/outer_marker_lit"),
        Flag(s => s.MiddleMarker, "sim/cockpit2/radios/indicators/middle_marker_lit"),
        Flag(s => s.InnerMarker, "sim/cockpit2/radios/indicators/inner_marker_lit"),
        Flag(s => s.Com1PowerOn, "sim/cockpit2/radios/actuators/com1_power"),
        Whole(s => s.AudioComSelection, "sim/cockpit2/radios/actuators/audio_com_selection"),
        Flag(s => s.TransponderIdent, "sim/cockpit2/radios/indicators/transponder_id"),
        Flag(s => s.AutopilotOn, "sim/cockpit2/autopilot/autopilot_on"),
        Whole(s => s.AutopilotState, "sim/cockpit/autopilot/autopilot_state"),
        Whole(s => s.FlightDirectorMode, "sim/cockpit2/autopilot/flight_director_mode"),
        Number(s => s.ApAltitudeFt, "sim/cockpit2/autopilot/altitude_dial_ft"),
        Number(s => s.ApHeadingDeg, "sim/cockpit2/autopilot/heading_dial_deg_mag_pilot"),
        Number(s => s.ApVerticalSpeedFpm, "sim/cockpit2/autopilot/vvi_dial_fpm"),
        Number(s => s.ApAirspeed, "sim/cockpit2/autopilot/airspeed_dial_kts_mach"),
        Number(s => s.WindUpMs, "sim/weather/aircraft/wind_now_y_msc"),
        Number(s => s.StationPressurePa, "sim/weather/aircraft/barometer_current_pas"),
        Number(s => s.AltimeterTemperatureErrorFt, "sim/weather/aircraft/altimeter_temperature_error"),
        Number(s => s.CloudBase1FtMsl, "sim/weather/region/cloud_base_msl_m", index: 0, scale: MetersToFeet),
        Number(s => s.CloudBase2FtMsl, "sim/weather/region/cloud_base_msl_m", index: 1, scale: MetersToFeet),
        Number(s => s.CloudBase3FtMsl, "sim/weather/region/cloud_base_msl_m", index: 2, scale: MetersToFeet),
        Number(s => s.CloudTops1FtMsl, "sim/weather/region/cloud_tops_msl_m", index: 0, scale: MetersToFeet),
        Number(s => s.CloudTops2FtMsl, "sim/weather/region/cloud_tops_msl_m", index: 1, scale: MetersToFeet),
        Number(s => s.CloudTops3FtMsl, "sim/weather/region/cloud_tops_msl_m", index: 2, scale: MetersToFeet),
        Number(s => s.CloudCover1, "sim/weather/region/cloud_coverage_percent", index: 0),
        Number(s => s.CloudCover2, "sim/weather/region/cloud_coverage_percent", index: 1),
        Number(s => s.CloudCover3, "sim/weather/region/cloud_coverage_percent", index: 2),
        Number(s => s.Rain, "sim/weather/region/rain_percent"),
        Number(s => s.PrecipitationOnAircraftRatio, "sim/weather/aircraft/precipitation_on_aircraft_ratio"),
        Number(s => s.RunwayFriction, "sim/weather/region/runway_friction"),
        Number(s => s.LocalTimeS, "sim/time/local_time_sec"),
        Whole(s => s.LocalDayOfYear, "sim/time/local_date_days"),
        Number(s => s.SunElevationDeg, "sim/graphics/scenery/sun_pitch_degrees"),
        Number(s => s.HeadYawDeg, "sim/graphics/view/pilots_head_psi"),
        Number(s => s.HeadPitchDeg, "sim/graphics/view/pilots_head_the"),
        Number(s => s.HeadRollDeg, "sim/graphics/view/pilots_head_phi"),
        Number(s => s.HeadXm, "sim/graphics/view/pilots_head_x"),
        Number(s => s.HeadYm, "sim/graphics/view/pilots_head_y"),
        Number(s => s.HeadZm, "sim/graphics/view/pilots_head_z"),
        Number(s => s.FieldOfViewDeg, "sim/graphics/view/field_of_view_deg"),
        Whole(s => s.ViewType, "sim/graphics/view/view_type"),
        Flag(s => s.ExternalView, "sim/graphics/view/view_is_external"),
        Number(s => s.FramePeriodS, "sim/time/framerate_period"),
        Whole(s => s.SurfaceType, "sim/flightmodel/ground/surface_texture_type"),
        Flag(s => s.Crashed, "sim/flightmodel2/misc/has_crashed"),
        Number(s => s.NoseGearForceN, "sim/flightmodel2/gear/tire_vertical_force_n_mtr", index: 0),
        Number(s => s.LeftGearForceN, "sim/flightmodel2/gear/tire_vertical_force_n_mtr", index: 1),
        Number(s => s.RightGearForceN, "sim/flightmodel2/gear/tire_vertical_force_n_mtr", index: 2),
        Number(s => s.TotalPitchRatio, "sim/cockpit2/controls/total_pitch_ratio"),
        Number(s => s.TotalRollRatio, "sim/cockpit2/controls/total_roll_ratio"),
        Number(s => s.TotalYawRatio, "sim/cockpit2/controls/total_heading_ratio"),
        Number(s => s.ControlForcePitchLb, "sim/flightmodel/misc/act_frc_ptch_lb"),
        Number(s => s.ControlForceRollLb, "sim/flightmodel/misc/act_frc_roll_lb"),
        Number(s => s.ControlForceYawLb, "sim/flightmodel/misc/act_frc_hdng_lb"),
        Number(s => s.CgOffsetLongM, "sim/flightmodel2/misc/cg_offset_z"),
        Number(s => s.CgOffsetLatM, "sim/flightmodel2/misc/cg_offset_x"),
        Number(s => s.FuelTotalKg, "sim/flightmodel/weight/m_fuel_total"),
        Number(s => s.PayloadKg, "sim/flightmodel/weight/m_fixed"),
        Number(s => s.EmptyWeightKg, "sim/aircraft/weight/acf_m_empty"),
        Number(s => s.MaxWeightKg, "sim/aircraft/weight/acf_m_max"),
        Number(s => s.AcfVsoKt, "sim/aircraft/view/acf_Vso"),
        Number(s => s.AcfVsKt, "sim/aircraft/view/acf_Vs"),
        Number(s => s.AcfVfeKt, "sim/aircraft/view/acf_Vfe"),
        Number(s => s.AcfVnoKt, "sim/aircraft/view/acf_Vno"),
        Number(s => s.AcfVneKt, "sim/aircraft/view/acf_Vne"),
        Number(s => s.AcfStallWarningAlphaDeg, "sim/aircraft/overflow/acf_stall_warn_alpha"),
        Text(s => s.TailNumber, "sim/aircraft/view/acf_tailnum"),
        Text(s => s.AircraftIcao, "sim/aircraft/view/acf_ICAO"),
        Flag(s => s.BatteryOn, "sim/cockpit2/electrical/battery_on", index: 0),
        Flag(s => s.GeneratorOn, "sim/cockpit2/electrical/generator_on", index: 0),
        Flag(s => s.AvionicsOn, "sim/cockpit2/switches/avionics_power_on"),
        Flag(s => s.BeaconOn, "sim/cockpit2/switches/beacon_on"),
        Flag(s => s.LandingLightOn, "sim/cockpit2/switches/landing_lights_on"),
        Flag(s => s.NavLightsOn, "sim/cockpit2/switches/navigation_lights_on"),
        Flag(s => s.StrobesOn, "sim/cockpit2/switches/strobe_lights_on"),
        Flag(s => s.TaxiLightOn, "sim/cockpit2/switches/taxi_light_on"),
        Flag(s => s.PitotHeatOn, "sim/cockpit2/ice/ice_pitot_heat_on_pilot"),
        // A panel without a standby battery leaves it unknown, so a step that wants it armed or off waits for nothing there.
        Computed(s => s.StandbyBatteryOn, [Batteries, StandbyBattery],
            v => v.Number(Batteries) is >= 2 && v.Number(StandbyBattery) is { } on ? on != 0 : null),
        Number(s => s.RadioDimmerRatio, "sim/cockpit2/switches/instrument_brightness_ratio", index: 1),
        Computed(s => s.DimmersHighestRatio, Dimmers, v => Highest(v, Dimmers)),
        // Add-ons that model their own stall horn leave X-Plane's flag at 0 through a full stall: REP does.
        // REP's horn is heard while its level is above zero (1 from about 50 KIAS with full flaps); its "on" stayed 0 through that stall.
        AnyFlag(s => s.StallWarning, "sim/flightmodel/failures/stallwarning", "simcoders/rep/stallwarning/on", "simcoders/rep/stallwarning/level"),
        Flag(s => s.OverG, "sim/flightmodel/failures/over_g"),
        Flag(s => s.OverVne, "sim/flightmodel/failures/over_vne"),
        Flag(s => s.OverVfe, "sim/flightmodel/failures/over_vfe"),
        Whole(s => s.Com1Khz, "sim/cockpit2/radios/actuators/com1_frequency_hz_833"),
        Whole(s => s.Com1StandbyKhz, "sim/cockpit2/radios/actuators/com1_standby_frequency_hz_833"),
        Whole(s => s.Com2Khz, "sim/cockpit2/radios/actuators/com2_frequency_hz_833"),
        Whole(s => s.Nav1Freq, "sim/cockpit2/radios/actuators/nav1_frequency_hz"),
        Whole(s => s.Nav2Freq, "sim/cockpit2/radios/actuators/nav2_frequency_hz"),
        Whole(s => s.TransponderCode, "sim/cockpit2/radios/actuators/transponder_code"),
        Whole(s => s.TransponderMode, "sim/cockpit2/radios/actuators/transponder_mode"),
        Flag(s => s.AutopilotServosOn, "sim/cockpit2/autopilot/servos_on"),
        Flag(s => s.InReplay, "sim/time/is_in_replay"),
        Number(s => s.ZuluTimeS, "sim/time/zulu_time_sec"),
        Number(s => s.WindVectorXMs, "sim/weather/aircraft/wind_now_x_msc"),
        Number(s => s.WindVectorZMs, "sim/weather/aircraft/wind_now_z_msc"),
        Number(s => s.TurbulenceFirstLayer, "sim/weather/aircraft/turbulence", index: 0),
        Number(s => s.QnhHpa, "sim/weather/aircraft/qnh_pas", scale: 0.01),
        Number(s => s.OutsideAirTempC, "sim/weather/aircraft/temperature_ambient_deg_c"),
        Number(s => s.VisibilitySm, "sim/weather/aircraft/visibility_reported_sm"),
        Computed(s => s.SimRate, [new("sim/time/sim_speed"), new("sim/time/ground_speed")],
            v => v.Number(new("sim/time/sim_speed")) * (v.Number(new("sim/time/ground_speed")) ?? 1)),
        Computed(s => s.ThrustN, Elements("sim/flightmodel/engine/POINT_thrust", MaxEngines), v => Sum(v, Elements("sim/flightmodel/engine/POINT_thrust", MaxEngines))),
        Computed(s => s.GearDeployRatio, Elements("sim/flightmodel2/gear/deploy_ratio", GearLegs), v => Mean(v, Elements("sim/flightmodel2/gear/deploy_ratio", GearLegs))),
        Computed(s => s.TrafficCount, [TrafficCountRef], v => OtherAircraft(v)),
        Computed(s => s.NearestTrafficNm, TrafficRefs, v => Nearest(v)?.DistanceM / MetersPerNm),
        Computed(s => s.NearestTrafficRelAltFt, TrafficRefs, v => Nearest(v)?.AltitudeM * MetersToFeet),
        Computed(s => s.NearestTrafficBearingDeg, TrafficRefs, v => Nearest(v)?.BearingDeg),
    ];

    /// <summary>Null indices subscribe to the whole dataref.</summary>
    public static readonly IReadOnlyList<(string Name, int[]? Indices)> Subscriptions = Fields
        .SelectMany(f => f.Datarefs).Append(SimTime).Append(AircraftName)
        .GroupBy(d => d.Name)
        .Select(g => (g.Key, g.Any(d => d.Index is null) ? null : g.Select(d => d.Index!.Value).Distinct().Order().ToArray()))
        .ToList();

    /// <summary>Datarefs that hold text, which X-Plane sends as bytes.</summary>
    public static readonly IReadOnlySet<string> TextDatarefs = Fields.Where(f => f.IsText).SelectMany(f => f.Datarefs).Select(d => d.Name).Append(AircraftName.Name).ToHashSet();

    /// <summary>One sample from the latest values, or null before X-Plane has sent its clock.</summary>
    public static TelemetrySample? Build(DatarefValues values, long wallTimeMs)
    {
        if (values.Number(SimTime) is not { } simTime) return null;

        var sample = new TelemetrySample { WallTimeMs = wallTimeMs, SimTimeS = simTime };
        foreach (var field in Fields) field.Fill(sample, values);
        return sample;
    }

    private static Dataref TrafficCountRef => new("sim/cockpit2/tcas/indicators/tcas_num_acf");

    private static Dataref[] TrafficRefs =>
    [
        TrafficCountRef,
        .. Elements("sim/cockpit2/tcas/indicators/relative_distance_mtrs", TrafficSlots, from: 1),
        .. Elements("sim/cockpit2/tcas/indicators/relative_altitude_mtrs", TrafficSlots, from: 1),
        .. Elements("sim/cockpit2/tcas/indicators/relative_bearing_degs", TrafficSlots, from: 1),
    ];

    private static Dataref[] Elements(string name, int count, int from = 0) => Enumerable.Range(from, count).Select(i => new Dataref(name, i)).ToArray();

    private static double? Sum(DatarefValues values, Dataref[] elements)
    {
        var known = elements.Select(values.Number).Where(v => v is not null).ToList();
        return known.Count == 0 ? null : known.Sum();
    }

    private static double? Highest(DatarefValues values, Dataref[] elements)
    {
        var known = elements.Select(values.Number).Where(v => v is not null).ToList();
        return known.Count == 0 ? null : known.Max();
    }

    private static double? Mean(DatarefValues values, Dataref[] elements)
    {
        var known = elements.Select(values.Number).Where(v => v is not null).ToList();
        return known.Count == 0 ? null : known.Average();
    }

    private static int? OtherAircraft(DatarefValues values) =>
        values.Number(TrafficCountRef) is { } slots ? Math.Max(0, (int)slots - 1) : null;

    private static (double DistanceM, double? AltitudeM, double? BearingDeg)? Nearest(DatarefValues values)
    {
        if (OtherAircraft(values) is not { } others) return null;

        var nearest = Enumerable.Range(1, Math.Min(others, TrafficSlots))
            .Select(i => (
                Distance: values.Number(new("sim/cockpit2/tcas/indicators/relative_distance_mtrs", i)),
                Altitude: values.Number(new("sim/cockpit2/tcas/indicators/relative_altitude_mtrs", i)),
                Bearing: values.Number(new("sim/cockpit2/tcas/indicators/relative_bearing_degs", i))))
            .Where(t => t.Distance is > 0)
            .OrderBy(t => t.Distance)
            .FirstOrDefault();
        return nearest.Distance is { } distance ? (distance, nearest.Altitude, nearest.Bearing) : null;
    }

    private static FieldSource Number(Expression<Func<TelemetrySample, double?>> field, string dataref, int? index = null, double scale = 1) =>
        From(field, new Dataref(dataref, index), v => v * scale);

    private static FieldSource Flag(Expression<Func<TelemetrySample, bool?>> field, string dataref, int? index = null) =>
        From<bool?>(field, new Dataref(dataref, index), v => v is null ? null : v != 0);

    /// <summary>True when any of the datarefs is set, false when none is, and unknown when the aircraft has none of them.</summary>
    private static FieldSource AnyFlag(Expression<Func<TelemetrySample, bool?>> field, params string[] datarefs)
    {
        var sources = datarefs.Select(d => new Dataref(d)).ToArray();
        return Computed<bool?>(field, sources, values =>
        {
            var known = sources.Select(values.Number).Where(v => v is not null).ToList();
            return known.Count == 0 ? null : known.Any(v => v != 0);
        });
    }

    private static FieldSource Whole(Expression<Func<TelemetrySample, int?>> field, string dataref, int? index = null) =>
        From<int?>(field, new Dataref(dataref, index), v => (int?)v);

    private static FieldSource Failed(Expression<Func<TelemetrySample, bool?>> field, string dataref) =>
        From<bool?>(field, new Dataref(dataref), v => v is null ? null : v == FailedNow);

    private static FieldSource Text(Expression<Func<TelemetrySample, string?>> field, string dataref)
    {
        var (name, set) = Setter(field);
        var source = new Dataref(dataref);
        return new FieldSource(name, [source], true, (sample, values) => set(sample, values.Text(source)));
    }

    private static FieldSource From<T>(Expression<Func<TelemetrySample, T>> field, Dataref source, Func<double?, T> convert)
    {
        var (name, set) = Setter(field);
        return new FieldSource(name, [source], false, (sample, values) => set(sample, convert(values.Number(source))));
    }

    private static FieldSource Computed<T>(Expression<Func<TelemetrySample, T>> field, Dataref[] sources, Func<DatarefValues, T> compute)
    {
        var (name, set) = Setter(field);
        return new FieldSource(name, sources, false, (sample, values) => set(sample, compute(values)));
    }

    /// <summary>
    /// The sample's properties are init-only, and it is built from a table rather than an object initializer,
    /// so each setter is taken from its property once, up front.
    /// </summary>
    private static (string Name, Action<TelemetrySample, T> Set) Setter<T>(Expression<Func<TelemetrySample, T>> field)
    {
        var property = (PropertyInfo)((MemberExpression)field.Body).Member;
        return (property.Name, property.SetMethod!.CreateDelegate<Action<TelemetrySample, T>>());
    }
}
