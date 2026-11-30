import type * as THREE_NS from 'three';

export interface ArrowLook {
  color: string;
  /** The shaft's width in CSS pixels. The head is sized from it, so every arrow keeps the same proportions. */
  width: number;
  opacity?: number;
  renderOrder: number;
}

/** In shaft widths: a slender head like a technical drawing's. */
const HEAD_LENGTH = 4.2;
const HEAD_WIDTH = 3.2;
const HEAD_MAX_SHARE = 0.35;
/** A thin dark edge, so a light arrow reads against the sky and a dark one against the ground. */
const EDGE_PX = 1;
const EDGE_COLOR = '#0b1420';
const EDGE_OPACITY = 0.5;

const FACE_CAMERA = 'faceCamera';

/** Call after the camera is aimed and before rendering. */
export function faceArrowsToCamera(scene: THREE_NS.Scene, renderer: THREE_NS.WebGLRenderer, camera: THREE_NS.Camera): void {
  scene.updateMatrixWorld();
  camera.updateMatrixWorld();
  scene.traverseVisible((object) => (object.userData[FACE_CAMERA] as ((r: THREE_NS.WebGLRenderer, c: THREE_NS.Camera) => void) | undefined)?.(renderer, camera));
}

/**
 * A flat arrow of constant width on screen, turned about its axis to face the camera. Length is in meters, width in pixels.
 * WebGL draws plain lines one pixel wide whatever `linewidth` says, so the shape is built from triangles each frame.
 */
export class VectorArrow {
  readonly group: THREE_NS.Group;
  private readonly fill: THREE_NS.Mesh;
  private readonly edge: THREE_NS.Mesh;
  private length = 0;

  constructor(
    private readonly three: typeof THREE_NS,
    private readonly look: ArrowLook,
  ) {
    const THREE = three;
    const opacity = look.opacity ?? 1;
    const material = (color: string, alpha: number) =>
      new THREE.MeshBasicMaterial({ color, transparent: true, opacity: alpha, depthTest: false, depthWrite: false, side: THREE.DoubleSide, fog: false });
    this.edge = this.mesh(material(EDGE_COLOR, EDGE_OPACITY * opacity), look.renderOrder - 0.5, EDGE_PX);
    this.fill = this.mesh(material(look.color, opacity), look.renderOrder, 0);
    this.group = new THREE.Group();
    this.group.add(this.edge, this.fill);
    this.group.visible = false;
  }

  /** The direction may be any length. Everything is in the parent's space. */
  point(from: THREE_NS.Vector3, direction: THREE_NS.Vector3, length: number): void {
    this.group.position.copy(from);
    this.group.quaternion.setFromUnitVectors(new this.three.Vector3(0, 1, 0), direction.clone().normalize());
    this.length = length;
    this.group.visible = true;
  }

  hide(): void {
    this.group.visible = false;
  }

  /**
   * Seven points (shaft and head, three triangles), rebuilt each frame by `faceCamera` once the camera is aimed.
   * Not in `onBeforeRender`: three.js has already uploaded the geometry by then, so a frame would show the shape made
   * for the previous frame's camera. A paused replay would then keep arrows shaped for the old view, tens of meters wide
   * after leaving the distant Free camera.
   */
  private mesh(material: THREE_NS.Material, renderOrder: number, grow: number): THREE_NS.Mesh {
    const THREE = this.three;
    const geometry = new THREE.BufferGeometry();
    geometry.setAttribute('position', new THREE.BufferAttribute(new Float32Array(7 * 3), 3));
    geometry.setIndex([0, 1, 2, 0, 2, 3, 4, 5, 6]);
    const mesh = new THREE.Mesh(geometry, material);
    mesh.renderOrder = renderOrder;
    mesh.frustumCulled = false;
    mesh.userData[FACE_CAMERA] = (renderer: THREE_NS.WebGLRenderer, camera: THREE_NS.Camera) => this.shape(mesh, renderer, camera, grow);
    return mesh;
  }

  private shape(mesh: THREE_NS.Mesh, renderer: THREE_NS.WebGLRenderer, camera: THREE_NS.Camera, grow: number): void {
    const THREE = this.three;
    const world = this.group.matrixWorld;
    const scale = new THREE.Vector3().setFromMatrixScale(world).x || 1;
    const middle = new THREE.Vector3(0, this.length / 2, 0).applyMatrix4(world);
    const toCamera = new THREE.Vector3().setFromMatrixPosition(camera.matrixWorld).applyMatrix4(world.clone().invert());

    // How many of this arrow's own units one pixel covers at its middle.
    const height = renderer.getSize(new THREE.Vector2()).y || 1;
    const perspective = camera as THREE_NS.PerspectiveCamera;
    const depth = Math.max(0.01, -middle.applyMatrix4(camera.matrixWorldInverse).z);
    const perPixel = perspective.isPerspectiveCamera ? (2 * depth * Math.tan((perspective.fov * Math.PI) / 360)) / perspective.zoom / height / scale : 0.01;

    // Across the shaft, square to it and to the line of sight, so the flat arrow faces the camera however it turns.
    const across = new THREE.Vector3(toCamera.z, 0, -toCamera.x);
    if (across.lengthSq() < 1e-9) across.set(1, 0, 0);
    across.normalize();

    const w = this.look.width * perPixel;
    const g = grow * perPixel;
    const head = Math.min(HEAD_LENGTH * w, this.length * HEAD_MAX_SHARE);
    const halfHead = ((HEAD_WIDTH / HEAD_LENGTH) * head) / 2;
    const neck = this.length - head;
    // The edge stands out by g all round: at the tip that is g over the sine of the head's half angle.
    const tip = this.length + (g * Math.hypot(head, halfHead)) / halfHead;
    const points: [number, number][] = [
      [-w / 2 - g, -g], [w / 2 + g, -g], [w / 2 + g, neck], [-w / 2 - g, neck],
      [-halfHead - 2 * g, neck - g], [halfHead + 2 * g, neck - g], [0, tip],
    ];
    const position = mesh.geometry.getAttribute('position') as THREE_NS.BufferAttribute;
    points.forEach(([x, y], i) => position.setXYZ(i, across.x * x, y, across.z * x));
    position.needsUpdate = true;
  }
}
