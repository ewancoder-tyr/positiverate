import type * as THREE_NS from 'three';
import type { Line2 } from 'three/examples/jsm/lines/Line2.js';
import type { LineGeometry } from 'three/examples/jsm/lines/LineGeometry.js';
import type { LineMaterial } from 'three/examples/jsm/lines/LineMaterial.js';

/** three.js's lines with a width, which plain WebGL lines can't have. */
export interface FatLines {
  Line2: typeof Line2;
  LineGeometry: typeof LineGeometry;
  LineMaterial: typeof LineMaterial;
}

interface LineLook {
  color: string;
  /** In screen pixels, the same at any distance. */
  width: number;
  opacity: number;
  depthWrite?: boolean;
}

/** The flight's path and its faint shadow on the ground, to read the height by. */
export class PathLines {
  private readonly materials: LineMaterial[] = [];
  private readonly shadow: Line2;

  constructor(
    private readonly fat: FatLines,
    scene: THREE_NS.Scene,
    points: THREE_NS.Vector3[],
  ) {
    const shadow = points.map((p) => p.clone().setY(0.2));
    this.add(scene, points, { color: '#ffffff', width: 3, opacity: 0.8 });
    this.shadow = this.add(scene, shadow, { color: '#2f3f33', width: 1.5, opacity: 0.08, depthWrite: false });
  }

  /** Over real terrain the land shows the height, so the shadow is only for flat ground. */
  showShadow(show: boolean): void {
    this.shadow.visible = show;
  }

  /** Line widths are in pixels, so the materials must know the size of the picture. */
  setSize(width: number, height: number): void {
    for (const material of this.materials) material.resolution.set(width, height);
  }

  private add(scene: THREE_NS.Scene, points: THREE_NS.Vector3[], look: LineLook): Line2 {
    const geometry = new this.fat.LineGeometry();
    geometry.setPositions(points.flatMap((p) => [p.x, p.y, p.z]));
    const material = new this.fat.LineMaterial({
      color: look.color,
      linewidth: look.width,
      transparent: true,
      opacity: look.opacity,
      depthWrite: look.depthWrite ?? true,
    });
    const line = new this.fat.Line2(geometry, material);
    scene.add(line);
    this.materials.push(material);
    return line;
  }
}
