import type * as THREE_NS from 'three';
import type { GLTFLoader as GLTFLoaderType } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { RAD } from './flight-path';
import { makeAircraft } from './scene-models';

/** Deflections are positive trailing edge down, the rudder's trailing edge left. */
export interface AircraftPose {
  /** How far the flaps are out, 0 to 1. */
  flapRatio?: number;
  elevatorDeg?: number;
  /** The left aileron. The right one moves the other way. */
  aileronDeg?: number;
  rudderDeg?: number;
  propellerRad?: number;
}

/** Where the trailing edge is at rest and which way a positive deflection moves it, in the aircraft's axes. */
export interface SurfaceDeflection {
  name: string;
  deg: number;
  trailingEdge: THREE_NS.Vector3;
  positive: THREE_NS.Vector3;
}

/** Which way each trailing edge moves for a positive deflection: down, and the rudder's to the left. */
const SURFACES: Record<string, [number, number, number]> = {
  aileronLeft: [0, -1, 0],
  aileronRight: [0, -1, 0],
  elevatorLeft: [0, -1, 0],
  elevatorRight: [0, -1, 0],
  rudder: [-1, 0, 0],
};

/** The model says where each hinge is and which way it runs. */
interface Hinged {
  node: THREE_NS.Object3D;
  home: THREE_NS.Vector3;
  axis: THREE_NS.Vector3;
  slide?: THREE_NS.Vector3;
  upDeg?: number;
  downDeg?: number;
  /** The middle of its trailing edge at rest, in the aircraft's axes. */
  trailingEdge: THREE_NS.Vector3;
  deg: number;
}

/** Until the model loads, or when it can't, a plain stand-in is shown and nothing moves. */
export class AircraftModel {
  readonly group: THREE_NS.Group;
  private readonly parts = new Map<string, Hinged>();
  private pose: AircraftPose = {};

  constructor(
    private readonly three: typeof THREE_NS,
    Loader: typeof GLTFLoaderType,
    /** Resolved against the page's address. Without one the stand-in stays. */
    modelUrl: string | undefined,
    onLoaded: () => void,
  ) {
    this.group = new three.Group();
    const standIn = makeAircraft(three);
    this.group.add(standIn);

    if (!modelUrl) return;
    new Loader().load(new URL(modelUrl, document.baseURI).href, (gltf) => {
      this.group.remove(standIn);
      this.group.add(gltf.scene);
      // Edges are measured with the aircraft at the origin and level, so they come out in its own axes.
      const { position, quaternion } = this.group;
      const [savedPosition, savedQuaternion] = [position.clone(), quaternion.clone()];
      position.set(0, 0, 0);
      quaternion.identity();
      this.group.updateMatrixWorld(true);
      gltf.scene.traverse((node) => {
        const axis = node.userData['axis'] as number[] | undefined;
        if (!axis) return;
        const slide = node.userData['slide'] as number[] | undefined;
        this.parts.set(node.name, {
          node,
          home: node.position.clone(),
          axis: new three.Vector3(...axis),
          slide: slide && new three.Vector3(...slide),
          upDeg: node.userData['upDeg'],
          downDeg: node.userData['downDeg'],
          trailingEdge: arrowAnchor(three, node),
          deg: 0,
        });
      });
      position.copy(savedPosition);
      quaternion.copy(savedQuaternion);
      this.set(this.pose);
      onLoaded();
    }, undefined, () => {
      // Without the model the stand-in stays.
    });
  }

  /** A reading the recording lacks leaves its part at rest. */
  set(pose: AircraftPose): void {
    this.pose = pose;
    const flaps = this.parts.get('flaps');
    const flap = Math.min(1, Math.max(0, pose.flapRatio ?? 0));
    this.turn('flaps', flap * (flaps?.downDeg ?? 0), flap);

    const aileron = pose.aileronDeg ?? 0;
    this.turn('aileronLeft', aileron);
    this.turn('aileronRight', oppositeAileron(aileron, this.parts.get('aileronRight')));
    this.turn('elevatorLeft', pose.elevatorDeg ?? 0);
    this.turn('elevatorRight', pose.elevatorDeg ?? 0);
    this.turn('rudder', pose.rudderDeg ?? 0);
    this.turn('propeller', (pose.propellerRad ?? 0) / RAD);
  }

  /** Empty while the stand-in is shown. */
  surfaces(): SurfaceDeflection[] {
    const out: SurfaceDeflection[] = [];
    for (const [name, positive] of Object.entries(SURFACES)) {
      const part = this.parts.get(name);
      if (part) out.push({ name, deg: part.deg, trailingEdge: part.trailingEdge, positive: new this.three.Vector3(...positive) });
    }
    return out;
  }

  private turn(name: string, degrees: number, slid = 0): void {
    const part = this.parts.get(name);
    if (!part) return;
    part.deg = degrees;
    part.node.quaternion.setFromAxisAngle(part.axis, degrees * RAD);
    part.node.position.copy(part.home);
    if (part.slide) part.node.position.addScaledVector(part.slide, slid);
  }
}

/** Ailerons go further up than down, so the other one is at the same share of its own travel, the other way. */
function oppositeAileron(degrees: number, part: Hinged | undefined): number {
  const up = part?.upDeg;
  const down = part?.downDeg;
  if (!up || !down) return -degrees;
  return degrees > 0 ? (-degrees / down) * up : (-degrees / up) * down;
}

/**
 * Where a surface's arrow starts: the middle of its aft edge. The rudder's trailing edge slopes, so the aft corner of its box is in the air
 * behind the fin; its arrow starts from the middle of the rudder instead.
 */
function arrowAnchor(three: typeof THREE_NS, node: THREE_NS.Object3D): THREE_NS.Vector3 {
  const box = new three.Box3().setFromObject(node);
  const center = box.getCenter(new three.Vector3());
  return node.name === 'rudder' ? center : new three.Vector3(center.x, center.y, box.max.z);
}
