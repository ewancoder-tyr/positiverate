import type * as THREE_NS from 'three';
import { ReplaySample } from './replay-sample';
import { RAD, lerp } from './flight-path';
import { VectorArrow } from './vector-arrow';

const G = 9.80665;
/** Weight is drawn this long, and lift to the same scale. */
const WEIGHT_ARROW_M = 7;
/** Thrust and drag are a tenth of the weight in cruise, so they're drawn longer to be visible. */
export const SMALL_FORCE_SCALE = 5;

export type ForceId = 'lift' | 'weight' | 'thrust' | 'drag' | 'side';
export const FORCE_COLORS: Record<ForceId, string> = { lift: '#4fc98f', weight: '#ff6464', thrust: '#74c6ea', drag: '#f4b942', side: '#c9a6f5' };

/** In newtons. */
export interface ForceReadout {
  lift: number;
  weight: number;
  thrust?: number;
  drag?: number;
  side?: number;
  liftVertical: number;
  liftHorizontal: number;
  netVertical: number;
  netAlong?: number;
}

/** One arrow per force, plus the vertical and horizontal parts of lift, thrust, and drag. */
export class ForceArrows {
  private readonly arrows = new Map<string, VectorArrow>();

  constructor(private readonly three: typeof THREE_NS, scene: THREE_NS.Scene) {
    const make = (key: string, color: string, faint: boolean) => {
      const arrow = faint
        ? new VectorArrow(three, { color, width: 1.5, opacity: 0.55, renderOrder: 9 })
        : new VectorArrow(three, { color, width: 2.5, opacity: 0.95, renderOrder: 10 });
      scene.add(arrow.group);
      this.arrows.set(key, arrow);
    };
    for (const id of Object.keys(FORCE_COLORS) as ForceId[]) make(id, FORCE_COLORS[id], false);
    for (const id of ['lift', 'thrust', 'drag'] as ForceId[]) {
      make(`${id}-v`, FORCE_COLORS[id], true);
      make(`${id}-h`, FORCE_COLORS[id], true);
    }
  }

  /** Arrows start at the aircraft's position, in world space. Returns null when the forces are off or the recording has none. */
  draw(aircraft: THREE_NS.Group, a: ReplaySample, b: ReplaySample, f: number, show: boolean, withParts: boolean): ForceReadout | null {
    const three = this.three;
    const lift = lerp(a.liftN, b.liftN, f);
    const kg = lerp(a.totalWeightKg, b.totalWeightKg, f);
    const on = show && lift !== undefined && kg !== undefined && kg > 0;
    for (const arrow of this.arrows.values()) arrow.hide();
    if (!on) return null;

    const weight = kg! * G;
    const perNewton = WEIGHT_ARROW_M / weight;
    const q = new three.Quaternion().setFromEuler(aircraft.rotation);
    const alpha = (lerp(a.alphaDeg, b.alphaDeg, f) ?? 0) * RAD;
    const body = (x: number, y: number, z: number) => new three.Vector3(x, y, z).applyQuaternion(q);
    // Body axes: nose along -Z, up along +Y, right wing along +X. Lift is square to the flight path, which runs alpha below the nose.
    const liftDir = body(0, Math.cos(alpha), -Math.sin(alpha));
    const pathDir = body(0, -Math.sin(alpha), -Math.cos(alpha));
    const vectors: Partial<Record<ForceId, THREE_NS.Vector3>> = {
      lift: liftDir.clone().multiplyScalar(lift!),
      weight: new three.Vector3(0, -weight, 0),
    };
    const thrust = lerp(a.thrustN, b.thrustN, f);
    const drag = lerp(a.dragN, b.dragN, f);
    const side = lerp(a.sideForceN, b.sideForceN, f);
    if (thrust !== undefined) vectors.thrust = body(0, 0, -1).multiplyScalar(thrust);
    if (drag !== undefined) vectors.drag = pathDir.clone().multiplyScalar(-drag);
    if (side !== undefined) vectors.side = body(1, 0, 0).multiplyScalar(side);

    const origin = aircraft.position;
    const place = (key: string, v: THREE_NS.Vector3, scale: number) => {
      const arrow = this.arrows.get(key);
      const length = v.length() * perNewton * scale;
      if (!arrow || length < 0.05) return;
      arrow.point(origin, v, length);
    };
    for (const [id, v] of Object.entries(vectors) as [ForceId, THREE_NS.Vector3][]) {
      place(id, v, id === 'thrust' || id === 'drag' || id === 'side' ? SMALL_FORCE_SCALE : 1);
      if (withParts && id !== 'weight' && id !== 'side') {
        const scale = id === 'lift' ? 1 : SMALL_FORCE_SCALE;
        place(`${id}-v`, new three.Vector3(0, v.y, 0), scale);
        place(`${id}-h`, new three.Vector3(v.x, 0, v.z), scale);
      }
    }

    const liftV = vectors.lift!.y;
    const up = liftV + (vectors.thrust?.y ?? 0) + (vectors.drag?.y ?? 0) - weight;
    return {
      lift: lift!,
      weight,
      thrust,
      drag,
      side,
      liftVertical: liftV,
      liftHorizontal: Math.hypot(vectors.lift!.x, vectors.lift!.z),
      netVertical: up,
      netAlong: thrust !== undefined && drag !== undefined ? thrust * pathDir.dot(body(0, 0, -1)) - drag : undefined,
    };
  }
}
