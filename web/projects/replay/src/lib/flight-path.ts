import { ReplaySample } from './replay-sample';

export const FT = 0.3048;
const EARTH_RADIUS_M = 6371000;
export const RAD = Math.PI / 180;
/** Without a runway or ground height in the recording, the ground is taken this far below the lowest point flown. */
const GROUND_BELOW_LOWEST_FT = 100;

/** Meters east and north of the first sample, and above the scene's zero. */
export interface Placed {
  e: number;
  n: number;
  h: number;
}

/** The scene's zero, in feet above sea level: the runway or ground under the first sample. */
export function groundFt(samples: ReplaySample[]): number {
  const first = samples[0];
  return first.altitudeFtMsl - (first.heightAboveRunwayFt ?? first.heightFtAgl ?? first.altitudeFtMsl - lowest(samples) + GROUND_BELOW_LOWEST_FT);
}

/**
 * Flat-earth layout around the first sample: over a practice area the earth's curve doesn't show.
 * A flight lower than where it began goes below zero, which the terrain shows as a valley.
 */
export function placeSamples(samples: ReplaySample[]): Placed[] {
  const first = samples[0];
  const zeroFt = groundFt(samples);
  const cosLat = Math.cos(first.latitudeDeg * RAD);
  return samples.map((s) => ({
    e: (s.longitudeDeg - first.longitudeDeg) * RAD * EARTH_RADIUS_M * cosLat,
    n: (s.latitudeDeg - first.latitudeDeg) * RAD * EARTH_RADIUS_M,
    h: (s.altitudeFtMsl - zeroFt) * FT,
  }));
}

function lowest(samples: ReplaySample[]): number {
  return Math.min(...samples.map((s) => s.altitudeFtMsl));
}

/** The last sample at or before `seconds` from the start of the recording. */
export function indexAt(samples: ReplaySample[], seconds: number): number {
  const target = samples[0].simTimeS + seconds;
  let low = 0;
  let high = samples.length - 1;
  while (low < high) {
    const mid = (low + high + 1) >> 1;
    if (samples[mid].simTimeS <= target) low = mid;
    else high = mid - 1;
  }
  return low;
}

/** A missing first reading gives undefined, a missing second gives the first. */
export function lerp(a: number | undefined, b: number | undefined, f: number): number | undefined {
  if (a === undefined || a === null) return undefined;
  if (b === undefined || b === null) return a;
  return a + (b - a) * f;
}

/** The short way round through north. */
export function lerpAngle(a: number, b: number, f: number): number {
  return a + ((((b - a + 540) % 360) - 180) * f);
}

/** A real propeller turns too fast to see, so the replay's turns at this share of the engine's speed. */
const PROPELLER_SHOWN_SHARE = 0.1;

/** Cumulative radians turned at each sample. */
export function propellerAngles(samples: ReplaySample[]): number[] {
  const angles = [0];
  for (let i = 1; i < samples.length; i++) {
    const seconds = Math.max(0, samples[i].simTimeS - samples[i - 1].simTimeS);
    angles.push(angles[i - 1] + ((samples[i - 1].engineRpm ?? 0) / 60) * 2 * Math.PI * PROPELLER_SHOWN_SHARE * seconds);
  }
  return angles;
}
