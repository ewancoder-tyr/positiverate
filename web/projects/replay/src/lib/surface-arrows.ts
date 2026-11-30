import type * as THREE_NS from 'three';
import type { SurfaceDeflection } from './aircraft-model';
import { VectorArrow } from './vector-arrow';

/** Base length plus a length per degree, so a degree or two is still a whole arrow. */
const BASE_M = 0.6;
const M_PER_DEG = 0.1;
/** Below this a surface counts as neutral. */
const MIN_DEG = 0.3;
export const SURFACE_COLOR = '#ff6fb5';

/** An arrow on each control surface's trailing edge, because a few degrees of travel can't be seen on the model. */
export class SurfaceArrows {
  private readonly arrows = new Map<string, VectorArrow>();

  constructor(
    private readonly three: typeof THREE_NS,
    private readonly aircraft: THREE_NS.Group,
  ) {}

  /**
   * With `asForce` each arrow is flipped to show the force on its surface: a trailing edge that goes down adds camber,
   * so the surface lifts. The length still comes from the deflection, not from a measured force.
   */
  draw(surfaces: SurfaceDeflection[], show: boolean, asForce: boolean): void {
    for (const arrow of this.arrows.values()) arrow.hide();
    if (!show) return;
    for (const s of surfaces) {
      if (Math.abs(s.deg) < MIN_DEG) continue;
      this.arrow(s.name).point(s.trailingEdge, s.positive.clone().multiplyScalar(Math.sign(s.deg) * (asForce ? -1 : 1)), BASE_M + Math.abs(s.deg) * M_PER_DEG);
    }
  }

  private arrow(name: string): VectorArrow {
    let arrow = this.arrows.get(name);
    if (!arrow) {
      arrow = new VectorArrow(this.three, { color: SURFACE_COLOR, width: 2, opacity: 0.95, renderOrder: 11 });
      this.aircraft.add(arrow.group);
      this.arrows.set(name, arrow);
    }
    return arrow;
  }
}
