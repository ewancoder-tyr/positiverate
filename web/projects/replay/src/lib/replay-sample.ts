/**
 * Only the time, the position, and the altitude are required; anything else is drawn when present.
 * Declared here so the replay depends on no server types.
 */
export interface ReplaySample {
  /** Seconds on the flight's clock. The timeline starts at the first sample's. */
  simTimeS: number;
  latitudeDeg: number;
  longitudeDeg: number;
  altitudeFtMsl: number;
  heightFtAgl?: number;
  heightAboveRunwayFt?: number;
  pitchDeg?: number;
  bankDeg?: number;
  headingDegTrue?: number;
  airspeedKt?: number;
  verticalSpeedFpm?: number;
  throttleRatio?: number;
  /** The flap lever, 0 to 1. */
  flapRatio?: number;
  engineRpm?: number;
  slipDeg?: number;
  loadFactorG?: number;
  onGround?: boolean;
  runwayName?: string;
  centerlineOffsetM?: number;
  runwayAlongM?: number;
  runwayLengthM?: number;
  glidepathDeg?: number;
  liftN?: number;
  dragN?: number;
  sideForceN?: number;
  thrustN?: number;
  totalWeightKg?: number;
  alphaDeg?: number;
  /** How far the flaps are out, 0 to 1. The lever is used where this is missing. */
  flapDeployedRatio?: number;
  /** Control surfaces, positive trailing edge down (the rudder's: left). The aileron is the left one. */
  elevatorDeg?: number;
  aileronDeg?: number;
  rudderDeg?: number;
  /** The air's velocity at the aircraft: X east, Z south, and up, in meters a second. */
  windVectorXMs?: number;
  windVectorZMs?: number;
  windUpMs?: number;
  outsideAirTempC?: number;
  qnhHpa?: number;
  visibilitySm?: number;
  cloudBase1FtMsl?: number;
  cloudBase2FtMsl?: number;
  cloudBase3FtMsl?: number;
  cloudCover1?: number;
  cloudCover2?: number;
  cloudCover3?: number;
  rain?: number;
}

/** A stretch to shade on the timeline, on the samples' clock. Not drawn without both ends. */
export interface ReplaySpan {
  startS?: number;
  endS?: number;
}
