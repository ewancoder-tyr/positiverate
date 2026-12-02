namespace PositiveRate.Protocol;

/// <summary>One moment of flight, in fixed units. Null means the source can't provide that field.</summary>
public sealed record TelemetrySample
{
    public long WallTimeMs { get; init; }
    public double SimTimeS { get; init; }

    public double? LatitudeDeg { get; init; }
    public double? LongitudeDeg { get; init; }
    public double? AltitudeFtMsl { get; init; }
    public double? HeightFtAgl { get; init; }
    public double? AirspeedKt { get; init; }
    public double? GroundSpeedKt { get; init; }
    public double? VerticalSpeedFpm { get; init; }
    public double? PitchDeg { get; init; }
    public double? BankDeg { get; init; }
    public double? HeadingDegTrue { get; init; }
    public double? LoadFactorG { get; init; }
    public double? SlipDeg { get; init; }
    public bool? OnGround { get; init; }

    public bool? Paused { get; init; }
    /// <summary>1 is real time. Anything else means the sim is accelerated.</summary>
    public double? SimRate { get; init; }

    public double? ThrottleRatio { get; init; }
    public double? FlapRatio { get; init; }
    public double? ElevatorTrimRatio { get; init; }
    public double? YokePitchRatio { get; init; }
    public double? EngineRpm { get; init; }

    // Everything below is recorded for later use and optional detail views.
    public double? AlphaDeg { get; init; }
    public double? BetaDeg { get; init; }
    public double? RollRateDegS { get; init; }
    public double? PitchRateDegS { get; init; }
    public double? YawRateDegS { get; init; }
    public double? HeadingDegMag { get; init; }
    public double? TrackDegTrue { get; init; }
    public double? TrueAirspeedKt { get; init; }
    public double? LoadAxialG { get; init; }
    public double? LoadSideG { get; init; }
    public bool? NoseGearOnGround { get; init; }
    public bool? LeftGearOnGround { get; init; }
    public bool? RightGearOnGround { get; init; }

    public double? IndicatedAltitudeFt { get; init; }
    public double? IndicatedVerticalSpeedFpm { get; init; }
    public double? DirectionalGyroDegMag { get; init; }
    public double? AltimeterSettingInHg { get; init; }

    public double? YokeRollRatio { get; init; }
    public double? RudderPedalRatio { get; init; }
    public double? ElevatorDeg { get; init; }
    public double? AileronDeg { get; init; }
    public double? RudderDeg { get; init; }
    public double? LeftBrakeRatio { get; init; }
    public double? RightBrakeRatio { get; init; }
    public double? ParkingBrakeRatio { get; init; }
    public double? FlapDeployedRatio { get; init; }
    public double? AileronTrimRatio { get; init; }
    public double? RudderTrimRatio { get; init; }

    public double? MixtureRatio { get; init; }
    public double? CarbHeatRatio { get; init; }
    public int? IgnitionKey { get; init; }
    public bool? EngineRunning { get; init; }
    public double? ManifoldInHg { get; init; }
    public double? OilPressurePsi { get; init; }
    /// <summary>In the aircraft's gauge units. X-Plane labels these Celsius, but a C172 reports values that look like Fahrenheit.</summary>
    public double? OilTempGaugeUnits { get; init; }
    public double? ChtGaugeUnits { get; init; }
    public double? EgtGaugeUnits { get; init; }
    public double? FuelFlowKgS { get; init; }

    public int? FuelSelector { get; init; }
    public double? FuelLeftKg { get; init; }
    public double? FuelRightKg { get; init; }
    public double? TotalWeightKg { get; init; }

    /// <summary>Perpendicular to the flight path, in the plane of symmetry.</summary>
    public double? LiftN { get; init; }

    public double? DragN { get; init; }

    /// <summary>Positive to the right.</summary>
    public double? SideForceN { get; init; }

    /// <summary>Total of all engines.</summary>
    public double? ThrustN { get; init; }

    // Aerodynamics
    public double? DynamicPressurePa { get; init; }
    public double? LiftCoefficient { get; init; }
    public double? DragCoefficient { get; init; }
    public double? AirDensityKgM3 { get; init; }
    public double? PressureAltitudeFt { get; init; }
    public double? Mach { get; init; }
    /// <summary>Positive climbing.</summary>
    public double? FlightPathDeg { get; init; }
    public double? PitchMomentNm { get; init; }
    public double? RollMomentNm { get; init; }
    public double? YawMomentNm { get; init; }
    /// <summary>How strongly the stall warning sounds, 0 to 1.</summary>
    public double? StallWarningRatio { get; init; }

    // Motion
    /// <summary>Velocity over the ground and through the air mass, east, metres per second.</summary>
    public double? VelocityEastMs { get; init; }
    public double? VelocityUpMs { get; init; }
    public double? VelocityNorthMs { get; init; }
    public double? AccelEastMs2 { get; init; }
    public double? AccelUpMs2 { get; init; }
    public double? AccelNorthMs2 { get; init; }
    /// <summary>Positive east.</summary>
    public double? MagneticVariationDeg { get; init; }

    // Instruments as the pilot sees them, including failures and errors
    public double? AirspeedIndicatorKt { get; init; }
    public double? AttitudeIndicatorPitchDeg { get; init; }
    public double? AttitudeIndicatorBankDeg { get; init; }
    /// <summary>The magnetic compass as it reads, with its turning and acceleration errors.</summary>
    public double? CompassHeadingDeg { get; init; }
    public double? AoaIndicatorDeg { get; init; }
    /// <summary>Vacuum gauge.</summary>
    public double? SuctionInHg { get; init; }
    public double? RadioAltitudeFt { get; init; }

    // Electrical
    public double? BusVolts { get; init; }
    /// <summary>Negative while charging.</summary>
    public double? BatteryAmps { get; init; }
    public double? GeneratorAmps { get; init; }
    public bool? LowVoltage { get; init; }

    // Engine and propeller
    public int? EngineCount { get; init; }
    /// <summary>Shaft power of engine 1.</summary>
    public double? EnginePowerW { get; init; }
    public double? EngineTorqueNm { get; init; }
    public double? PropRpm { get; init; }
    /// <summary>Constant-speed propeller lever, for complex aircraft.</summary>
    public double? PropLeverRatio { get; init; }
    public double? FuelPressurePsi { get; init; }
    /// <summary>0 none to 1 fully blocked.</summary>
    public double? CarbIceRatio { get; init; }
    /// <summary>Only where the aircraft has the gauge.</summary>
    public double? CarbTempC { get; init; }
    public double? CowlFlapRatio { get; init; }
    public bool? FuelPumpOn { get; init; }
    public bool? PrimerOn { get; init; }
    public bool? StarterEngaged { get; init; }
    /// <summary>Turbine engines, engine 1.</summary>
    public double? N1Percent { get; init; }
    /// <summary>Turbine engines, engine 2.</summary>
    public double? N1Percent2 { get; init; }
    public double? N2Percent { get; init; }
    public double? N2Percent2 { get; init; }
    /// <summary>Interstage turbine temperature.</summary>
    public double? IttC { get; init; }
    public double? IttC2 { get; init; }

    // Systems for larger aircraft
    /// <summary>Landing gear, 0 up to 1 down and locked, averaged over the gear. Fixed gear reads 1.</summary>
    public double? GearDeployRatio { get; init; }
    public bool? GearHandleDown { get; init; }
    public bool? GearWarning { get; init; }
    public double? SpeedbrakeRatio { get; init; }
    public double? CabinAltitudeFt { get; init; }
    public bool? MasterWarning { get; init; }
    public bool? MasterCaution { get; init; }
    public double? DoorOpenRatio { get; init; }
    public bool? NosewheelSteeringOn { get; init; }

    // Icing
    /// <summary>0 clear to 1 fully iced.</summary>
    public double? PitotIceRatio { get; init; }
    public double? AirframeIceRatio { get; init; }
    public double? InletIceRatio { get; init; }

    // Failures set in X-Plane: true while the system is failed
    public bool? RandomFailuresEnabled { get; init; }
    public bool? EngineFailed { get; init; }
    public bool? EngineFire { get; init; }
    public bool? EngineSeized { get; init; }
    public bool? FuelBlocked { get; init; }
    public bool? MagnetoLeftFailed { get; init; }
    public bool? MagnetoRightFailed { get; init; }
    public bool? PitotFailed { get; init; }
    public bool? StaticFailed { get; init; }
    public bool? PitotHeatFailed { get; init; }
    public bool? VacuumFailed { get; init; }
    public bool? AlternatorFailed { get; init; }
    public bool? BatteryFailed { get; init; }
    public bool? ElectricalFailed { get; init; }
    public bool? AirspeedIndicatorFailed { get; init; }
    public bool? AttitudeIndicatorFailed { get; init; }
    public bool? AltimeterFailed { get; init; }
    public bool? VsiFailed { get; init; }
    public bool? HeadingIndicatorFailed { get; init; }
    public bool? TurnCoordinatorFailed { get; init; }
    public bool? StallWarningFailed { get; init; }
    public bool? FlapsFailed { get; init; }
    public bool? ElevatorTrimFailed { get; init; }
    public bool? ElevatorTrimRunaway { get; init; }
    public bool? Com1Failed { get; init; }
    public bool? Nav1Failed { get; init; }
    public bool? TransponderFailed { get; init; }

    // Navigation and radios
    /// <summary>Course deviation, dots, positive when the course is to the right.</summary>
    public double? Nav1CdiDots { get; init; }
    public double? Nav1GlideslopeDots { get; init; }
    /// <summary>0 off (flag), 1 to, 2 from.</summary>
    public int? Nav1ToFrom { get; init; }
    public double? Nav1ObsDeg { get; init; }
    public double? Nav1DmeNm { get; init; }
    /// <summary>Magnetic bearing to the station.</summary>
    public double? Nav1BearingDeg { get; init; }
    public int? AdfFrequencyKhz { get; init; }
    public double? AdfRelativeBearingDeg { get; init; }
    /// <summary>To the active waypoint.</summary>
    public double? GpsDistanceNm { get; init; }
    public double? GpsBearingDeg { get; init; }
    public double? GpsCdiDots { get; init; }
    /// <summary>The GPS's vertical deviation, dots, on an approach that has a glidepath (LPV, LNAV/VNAV, LNAV+V).</summary>
    public double? GpsGlidepathDots { get; init; }
    public bool? OuterMarker { get; init; }
    public bool? MiddleMarker { get; init; }
    public bool? InnerMarker { get; init; }
    public bool? Com1PowerOn { get; init; }
    /// <summary>Which COM radio the audio panel transmits on.</summary>
    public int? AudioComSelection { get; init; }
    public bool? TransponderIdent { get; init; }

    public bool? AutopilotOn { get; init; }
    /// <summary>X-Plane's autopilot mode bit field.</summary>
    public int? AutopilotState { get; init; }
    /// <summary>0 off, 1 flight director only, 2 autopilot.</summary>
    public int? FlightDirectorMode { get; init; }
    public double? ApAltitudeFt { get; init; }
    public double? ApHeadingDeg { get; init; }
    public double? ApVerticalSpeedFpm { get; init; }
    /// <summary>Knots, or Mach when the autopilot is in Mach mode.</summary>
    public double? ApAirspeed { get; init; }

    // Weather
    /// <summary>Vertical air movement at the aircraft: thermals, ridge lift, downdrafts.</summary>
    public double? WindUpMs { get; init; }
    /// <summary>Outside static pressure at the aircraft.</summary>
    public double? StationPressurePa { get; init; }
    /// <summary>How far a correctly set altimeter is off because of non-standard temperature.</summary>
    public double? AltimeterTemperatureErrorFt { get; init; }
    /// <summary>Lowest cloud layer. X-Plane has three.</summary>
    public double? CloudBase1FtMsl { get; init; }
    public double? CloudBase2FtMsl { get; init; }
    public double? CloudBase3FtMsl { get; init; }
    public double? CloudTops1FtMsl { get; init; }
    public double? CloudTops2FtMsl { get; init; }
    public double? CloudTops3FtMsl { get; init; }
    /// <summary>Cloud cover as X-Plane reports it (unverified scale: check 0 to 1 or 0 to 100 before grading on it).</summary>
    public double? CloudCover1 { get; init; }
    public double? CloudCover2 { get; init; }
    public double? CloudCover3 { get; init; }
    public double? Rain { get; init; }
    public double? PrecipitationOnAircraftRatio { get; init; }
    /// <summary>Runway wetness or contamination as X-Plane reports it; 0 is dry.</summary>
    public double? RunwayFriction { get; init; }

    // Time and light
    /// <summary>Since local midnight in the sim.</summary>
    public double? LocalTimeS { get; init; }
    /// <summary>0 is January 1.</summary>
    public int? LocalDayOfYear { get; init; }
    /// <summary>Below -6 is after civil twilight, which the FAA uses for night currency.</summary>
    public double? SunElevationDeg { get; init; }

    // Where the pilot is looking, and how the sim is running
    /// <summary>Head direction relative to the nose, positive right: shows clearing turns and outside scan.</summary>
    public double? HeadYawDeg { get; init; }
    /// <summary>Positive up. Looking down is looking at the panel.</summary>
    public double? HeadPitchDeg { get; init; }
    public double? HeadRollDeg { get; init; }
    /// <summary>Eye position in the aircraft, metres. Shows whether the seat position is repeatable.</summary>
    public double? HeadXm { get; init; }
    public double? HeadYm { get; init; }
    public double? HeadZm { get; init; }
    public double? FieldOfViewDeg { get; init; }
    /// <summary>X-Plane view code; 1026 is the 3D cockpit.</summary>
    public int? ViewType { get; init; }
    public bool? ExternalView { get; init; }
    /// <summary>Seconds per frame. X-Plane slows its own clock below about 19 frames per second.</summary>
    public double? FramePeriodS { get; init; }

    // Ground and handling
    /// <summary>X-Plane's code for the surface under the aircraft: paved, grass, dirt, water.</summary>
    public int? SurfaceType { get; init; }
    /// <summary>The sim has declared the aircraft crashed. Its flight model stops, so later readings are not flying.</summary>
    public bool? Crashed { get; init; }
    /// <summary>Vertical tire force, newtons: which wheel touched first and how hard. Same gear order as the on-ground flags.</summary>
    public double? NoseGearForceN { get; init; }
    public double? LeftGearForceN { get; init; }
    public double? RightGearForceN { get; init; }

    // Controls
    /// <summary>Combined pitch command from the pilot and the autopilot.</summary>
    public double? TotalPitchRatio { get; init; }
    public double? TotalRollRatio { get; init; }
    public double? TotalYawRatio { get; init; }
    /// <summary>Control force on the yoke, pounds. Unproven: reads 0 with the Reality Expansion Pack C172.</summary>
    public double? ControlForcePitchLb { get; init; }
    public double? ControlForceRollLb { get; init; }
    public double? ControlForceYawLb { get; init; }

    // Weight and balance
    /// <summary>Center of gravity offset from the aircraft's reference, longitudinal, metres, as X-Plane reports it.</summary>
    public double? CgOffsetLongM { get; init; }
    public double? CgOffsetLatM { get; init; }
    public double? FuelTotalKg { get; init; }
    /// <summary>Pilot, passengers, and baggage.</summary>
    public double? PayloadKg { get; init; }
    public double? EmptyWeightKg { get; init; }
    public double? MaxWeightKg { get; init; }

    // The aircraft's own limits, as its X-Plane model defines them
    /// <summary>Stall speed in landing configuration. From the model, not the POH: check before use.</summary>
    public double? AcfVsoKt { get; init; }
    public double? AcfVsKt { get; init; }
    public double? AcfVfeKt { get; init; }
    public double? AcfVnoKt { get; init; }
    public double? AcfVneKt { get; init; }
    public double? AcfStallWarningAlphaDeg { get; init; }
    public string? TailNumber { get; init; }
    public string? AircraftIcao { get; init; }

    // Other traffic, from X-Plane's traffic list (includes VATSIM traffic when the client feeds it)
    public int? TrafficCount { get; init; }
    public double? NearestTrafficNm { get; init; }
    /// <summary>Positive above us.</summary>
    public double? NearestTrafficRelAltFt { get; init; }
    /// <summary>Relative to the nose.</summary>
    public double? NearestTrafficBearingDeg { get; init; }

    public bool? BatteryOn { get; init; }
    public bool? GeneratorOn { get; init; }
    public bool? AvionicsOn { get; init; }
    public bool? BeaconOn { get; init; }
    public bool? LandingLightOn { get; init; }
    public bool? NavLightsOn { get; init; }
    public bool? StrobesOn { get; init; }
    public bool? TaxiLightOn { get; init; }
    public bool? PitotHeatOn { get; init; }
    /// <summary>The G1000's standby battery: X-Plane's second battery. Armed counts as on. Unknown on an aircraft with one battery.</summary>
    public bool? StandbyBatteryOn { get; init; }

    /// <summary>The knob that lights the radios' displays, 0 fully counterclockwise.</summary>
    public double? RadioDimmerRatio { get; init; }
    /// <summary>The brightest of the panel's dimmers (panel, radio, pedestal, standby instruments, glareshield), 0 when all are fully counterclockwise. The cabin's flood lights are not among them.</summary>
    public double? DimmersHighestRatio { get; init; }

    public bool? StallWarning { get; init; }
    public bool? OverG { get; init; }
    public bool? OverVne { get; init; }
    public bool? OverVfe { get; init; }

    public int? Com1Khz { get; init; }
    public int? Com1StandbyKhz { get; init; }
    public int? Com2Khz { get; init; }
    /// <summary>Tens of kHz, as X-Plane reports: 11210 is 112.10 MHz.</summary>
    public int? Nav1Freq { get; init; }
    public int? Nav2Freq { get; init; }
    public int? TransponderCode { get; init; }
    public int? TransponderMode { get; init; }

    public bool? AutopilotServosOn { get; init; }
    public bool? InReplay { get; init; }
    public double? ZuluTimeS { get; init; }

    /// <summary>Wind as X-Plane's world vector: X east, Z south.</summary>
    public double? WindVectorXMs { get; init; }
    public double? WindVectorZMs { get; init; }
    public double? TurbulenceFirstLayer { get; init; }
    public double? QnhHpa { get; init; }
    public double? OutsideAirTempC { get; init; }
    public double? VisibilitySm { get; init; }

    // Position relative to the runway in use. Null when no airport is near.
    public string? AirportIdent { get; init; }
    public string? RunwayName { get; init; }
    /// <summary>Right of the centerline is positive.</summary>
    public double? CenterlineOffsetM { get; init; }
    /// <summary>Along the runway from the threshold. Negative is before it.</summary>
    public double? RunwayAlongM { get; init; }
    public double? HeightAboveRunwayFt { get; init; }
    public double? GlidepathDeg { get; init; }
    public double? RunwayLengthM { get; init; }

    // The aircraft and the wind relative to the runway in use, worked out by the connector. Null when no airport is near.
    /// <summary>The nose relative to the runway's direction, positive to the right: the crab angle on final, and what is near zero at a touchdown without crab.</summary>
    public double? RunwayHeadingOffDeg { get; init; }
    /// <summary>Speed over the ground across the runway, positive to the right: the sideways drift.</summary>
    public double? RunwayDriftKt { get; init; }
    /// <summary>The wind's component across the runway, positive from the right.</summary>
    public double? CrosswindKt { get; init; }
    /// <summary>The wind's component along the runway, positive from ahead.</summary>
    public double? HeadwindKt { get; init; }
    /// <summary>Bank toward the side the crosswind comes from, positive with the upwind wing low. Unknown in a crosswind too light to have a side.</summary>
    public double? BankIntoWindDeg { get; init; }
    /// <summary>Aileron control toward the side the crosswind comes from, 1 is full. Unknown in a crosswind too light to have a side.</summary>
    public double? RollIntoWindRatio { get; init; }
    /// <summary>The main wheel on the side away from the crosswind is on the ground. Unknown in a crosswind too light to have a side.</summary>
    public bool? DownwindGearOnGround { get; init; }
}
