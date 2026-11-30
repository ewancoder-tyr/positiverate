import type * as THREE_NS from 'three';
import { ReplaySample } from './replay-sample';
import { lerp } from './flight-path';
import { VectorArrow } from './vector-arrow';

export const WIND_COLOR = '#4d8fe8';
const KT_PER_MS = 1.943844;
/** Base length plus a length per knot: a light wind is still a whole arrow, and 20 kt is about the wingspan. */
const BASE_M = 2;
const M_PER_KT = 0.5;
/** Stops short of the aircraft and a little above it, so it never runs through the model. */
const GAP_M = 3;
const ABOVE_M = 2.5;
const CALM_KT = 1;

/** Comes from upwind and points the way the air moves, rising or sinking included. Upright to the world, not to the aircraft. */
export class WindArrow {
  private readonly arrow: VectorArrow;

  constructor(
    private readonly three: typeof THREE_NS,
    scene: THREE_NS.Scene,
  ) {
    this.arrow = new VectorArrow(three, { color: WIND_COLOR, width: 3, opacity: 0.9, renderOrder: 8 });
    scene.add(this.arrow.group);
  }

  draw(at: THREE_NS.Vector3, a: ReplaySample, b: ReplaySample, f: number, show: boolean): void {
    const east = lerp(a.windVectorXMs, b.windVectorXMs, f);
    const south = lerp(a.windVectorZMs, b.windVectorZMs, f);
    if (!show || east === undefined || south === undefined) return this.arrow.hide();
    // The scene's axes are X east, Y up, Z south, the same as X-Plane's wind vector.
    const air = new this.three.Vector3(east, lerp(a.windUpMs, b.windUpMs, f) ?? 0, south);
    const kt = air.length() * KT_PER_MS;
    if (kt < CALM_KT) return this.arrow.hide();
    const length = BASE_M + kt * M_PER_KT;
    const direction = air.normalize();
    const start = at.clone().add(new this.three.Vector3(0, ABOVE_M, 0)).addScaledVector(direction, -(length + GAP_M));
    this.arrow.point(start, direction, length);
  }
}
