import type * as THREE_NS from 'three';
import type { OrbitControls as OrbitControlsType } from 'three/examples/jsm/controls/OrbitControls.js';
import type { GLTFLoader as GLTFLoaderType } from 'three/examples/jsm/loaders/GLTFLoader.js';
import { ReplaySample } from './replay-sample';
import { AircraftModel } from './aircraft-model';
import { FT, Placed, RAD, groundFt, indexAt, lerp, lerpAngle, placeSamples, propellerAngles } from './flight-path';
import { ForceArrows, ForceReadout } from './force-arrows';
import { SurfaceArrows } from './surface-arrows';
import { faceArrowsToCamera } from './vector-arrow';
import { WindArrow } from './wind-arrow';
import { FatLines, PathLines } from './path-lines';
import { ElevationTiles } from './elevation-tiles';
import { Imagery, ImagerySource, MapGround } from './map-ground';
import { addRunway, makeMarker } from './scene-models';

/**
 * Chase follows behind the aircraft, cockpit looks out of it, and free orbits the whole flight.
 * Ailerons, elevator, and rudder are close-ups of those surfaces, from a camera that banks and pitches with the aircraft.
 */
export type ReplayView = 'chase' | 'cockpit' | 'free' | 'ailerons' | 'elevator' | 'rudder';

export interface ReplayLayers {
  forces: boolean;
  /** The vertical and horizontal parts of lift, thrust, and drag. */
  forceParts: boolean;
  surfaces: boolean;
  /** Surface arrows show the force each deflection makes rather than the way the surface moved. */
  surfaceForces: boolean;
  wind: boolean;
}

/** Cameras fixed to the aircraft, in its axes: meters right, up, and aft of the model's origin. */
const FIXED_VIEWS: Partial<Record<ReplayView, { eye: [number, number, number]; target: [number, number, number] }>> = {
  cockpit: { eye: [0, 0.95, -0.9], target: [0, 0.2, -30] },
  // From straight behind at the height of the wing, so an aileron that is down shows under it and one that is up above it.
  ailerons: { eye: [0, 1.1, 8.6], target: [0, 0.45, 0.9] },
  elevator: { eye: [3.1, 1.2, 9.1], target: [0, -0.5, 4.9] },
  rudder: { eye: [0, 2.5, 8.4], target: [0, 0.1, 5.2] },
};

/**
 * The haze hides the edge of the ground. In the free view, which can stand far off, it moves out with the camera
 * so that what is in view is never hazed.
 */
const FOG_NEAR_M = 4000;
const FOG_FAR_M = 26000;
const FOG_NEAR_PER_DISTANCE = 4;
const FOG_FAR_PER_DISTANCE = 10;
/** The camera sees a little past the haze, and the ground reaches past both. */
const FAR_PER_FOG = 2.3;
const GROUND_SIZE_M = 600000;

const SKY_LIGHT = 2.2;
const SUN_LIGHT = 1.6;
const SUN_POSITION: [number, number, number] = [3000, 6000, 2000];
/** What the lights multiply a level surface's color by: three.js divides both by π for a matt surface. */
const LIGHT_ON_LEVEL = (SKY_LIGHT + SUN_LIGHT * (SUN_POSITION[1] / Math.hypot(...SUN_POSITION))) / Math.PI;
const PLAIN_GROUND = '#5d7a55';
/** A flat grid where there is no map, and the same lines drawn into the map, where they follow the terrain. */
const GRID_SPACING_M = 500;
const GRID_COLOR = '#46604a';
const GRID_SIZE_M = 40000;

const CHASE_PITCH = 17 * RAD;
const CHASE_DISTANCE = 32;
const CHASE_MIN_DISTANCE = 6;
const CHASE_MAX_DISTANCE = 600;
const DRAG_SENSITIVITY = 0.008;
/** Beyond this the aircraft is too small to see in the chase view, so a dot marks it. */
const MARKER_CHASE_DISTANCE = 200;
/** The aircraft model's origin is this far above its wheels. */
const MODEL_HEIGHT_M = 1.5;

/**
 * Knows nothing of playback: it draws the moment it is told to, and sets `dirty` when the picture changes without a call
 * (a map tile arrived, the view was dragged).
 */
export class ReplayScene {
  /** True when what is on screen is no longer what `draw` would draw. */
  dirty = true;

  private readonly renderer: THREE_NS.WebGLRenderer;
  private readonly scene: THREE_NS.Scene;
  private readonly camera: THREE_NS.PerspectiveCamera;
  private readonly controls: OrbitControlsType;
  private readonly model: AircraftModel;
  private readonly aircraft: THREE_NS.Group;
  private readonly propeller: number[];
  private readonly marker: THREE_NS.Sprite;
  private readonly path: PathLines;
  private readonly ground: THREE_NS.Mesh;
  private readonly grid: THREE_NS.GridHelper;
  /** The scene's zero, in meters above sea level: the ground under the first moment of the recording. */
  private readonly zeroMslM: number;
  private readonly map: MapGround;
  private readonly forces: ForceArrows;
  private readonly surfaceArrows: SurfaceArrows;
  private readonly wind: WindArrow;
  private readonly placed: Placed[];
  /** The middle of the flight and how far it reaches, for the free view. */
  private readonly center: { x: number; y: number; z: number; radius: number };
  private readonly resizeObserver: ResizeObserver;
  private view: ReplayView = 'chase';
  private chaseYaw = 0;
  private chasePitch = CHASE_PITCH;
  private chaseDistance = CHASE_DISTANCE;
  private dragging = false;

  constructor(
    private readonly three: typeof THREE_NS,
    Orbit: typeof OrbitControlsType,
    Loader: typeof GLTFLoaderType,
    modelUrl: string | undefined,
    fat: FatLines,
    element: HTMLElement,
    private readonly samples: ReplaySample[],
    mapOpacity: number,
    terrain: boolean,
    elevation: ElevationTiles,
    imagery: Imagery,
    onImagery: (source: ImagerySource) => void,
  ) {
    const THREE = three;
    const renderer = new THREE.WebGLRenderer({ antialias: true, stencil: true });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    // Sized by its box, not by the renderer.
    renderer.domElement.style.cssText = 'display: block; width: 100%; height: 100%;';
    element.appendChild(renderer.domElement);
    this.renderer = renderer;

    const scene = new THREE.Scene();
    scene.background = new THREE.Color('#9fc4dc');
    scene.fog = new THREE.Fog('#9fc4dc', FOG_NEAR_M, FOG_FAR_M);
    this.scene = scene;
    this.camera = new THREE.PerspectiveCamera(55, 16 / 9, 0.5, FOG_FAR_M * FAR_PER_FOG);

    scene.add(new THREE.HemisphereLight('#ffffff', '#55665a', SKY_LIGHT));
    const sun = new THREE.DirectionalLight('#ffffff', SUN_LIGHT);
    sun.position.set(...SUN_POSITION);
    scene.add(sun);

    const first = samples[0];
    this.placed = placeSamples(samples);

    // Flat layers are painted in order (plain ground, grid, map, runway), because they're too close together for the depth buffer at a distance.
    // With terrain the map also hides what is behind it, and the plain ground drops to sea level, below any land.
    const ground = new THREE.Mesh(new THREE.PlaneGeometry(GROUND_SIZE_M, GROUND_SIZE_M), new THREE.MeshLambertMaterial({ color: PLAIN_GROUND, depthWrite: false }));
    ground.renderOrder = -4;
    ground.rotation.x = -Math.PI / 2;
    scene.add(ground);
    this.ground = ground;
    const grid = new THREE.GridHelper(GRID_SIZE_M, GRID_SIZE_M / GRID_SPACING_M, GRID_COLOR, GRID_COLOR);
    grid.position.y = -0.1;
    (grid.material as THREE_NS.Material).depthWrite = false;
    grid.renderOrder = -3;
    scene.add(grid);
    this.grid = grid;

    this.zeroMslM = groundFt(samples) * FT;
    this.map = new MapGround(
      THREE,
      scene,
      first.latitudeDeg,
      first.longitudeDeg,
      renderer.capabilities.getMaxAnisotropy(),
      () => (this.dirty = true),
      { terrain, elevation, zeroMslM: this.zeroMslM, plainColor: PLAIN_GROUND, gridSpacingM: GRID_SPACING_M, gridColor: GRID_COLOR, lightOnLevel: LIGHT_ON_LEVEL, imagery, onImagery },
      mapOpacity,
    );

    // Where the aircraft sat on the ground, the sim's ground height is known; the terrain is lined up with it there.
    const onGround = samples.find((s) => s.onGround && s.heightFtAgl !== undefined && s.heightFtAgl !== null);
    if (onGround) void this.map.calibrate(onGround.latitudeDeg, onGround.longitudeDeg, (onGround.altitudeFtMsl - onGround.heightFtAgl!) * FT);

    addRunway(THREE, scene, samples, this.placed);

    const points = this.placed.map((p) => new THREE.Vector3(p.e, p.h, -p.n));
    this.path = new PathLines(fat, scene, points);
    this.layTerrain(terrain);

    this.model = new AircraftModel(THREE, Loader, modelUrl, () => (this.dirty = true));
    this.aircraft = this.model.group;
    this.propeller = propellerAngles(samples);
    scene.add(this.aircraft);
    this.forces = new ForceArrows(THREE, scene);
    this.surfaceArrows = new SurfaceArrows(THREE, this.aircraft);
    this.wind = new WindArrow(THREE, scene);
    this.marker = makeMarker(THREE);
    scene.add(this.marker);

    const box = new THREE.Box3().setFromPoints(points);
    const c = box.getCenter(new THREE.Vector3());
    this.center = { x: c.x, y: c.y, z: c.z, radius: Math.max(300, box.getSize(new THREE.Vector3()).length() / 2) };

    this.controls = new Orbit(this.camera, renderer.domElement);
    this.controls.enabled = false;
    this.controls.addEventListener('change', () => (this.dirty = true));

    this.addChaseControls(renderer.domElement);

    this.resizeObserver = new ResizeObserver(() => {
      const width = element.clientWidth;
      const height = element.clientHeight;
      renderer.setSize(width, height, false);
      this.path.setSize(width, height);
      this.camera.aspect = width / Math.max(1, height);
      this.camera.updateProjectionMatrix();
      this.dirty = true;
    });
    this.resizeObserver.observe(element);
  }

  /** `time` is in seconds from the start of the recording. Returns the forces when they are shown and the recording has them. */
  draw(time: number, show: ReplayLayers): ForceReadout | null {
    this.dirty = false;

    const samples = this.samples;
    const i = indexAt(samples, time);
    const j = Math.min(samples.length - 1, i + 1);
    const span = samples[j].simTimeS - samples[i].simTimeS;
    const f = span > 0 ? Math.min(1, (samples[0].simTimeS + time - samples[i].simTimeS) / span) : 0;
    const a = this.placed[i];
    const b = this.placed[j];
    const x = a.e + (b.e - a.e) * f;
    const y = a.h + (b.h - a.h) * f;
    const z = -(a.n + (b.n - a.n) * f);
    const heading = lerpAngle(samples[i].headingDegTrue ?? 0, samples[j].headingDegTrue ?? 0, f);
    const pitch = (samples[i].pitchDeg ?? 0) + ((samples[j].pitchDeg ?? 0) - (samples[i].pitchDeg ?? 0)) * f;
    const bank = (samples[i].bankDeg ?? 0) + ((samples[j].bankDeg ?? 0) - (samples[i].bankDeg ?? 0)) * f;

    this.aircraft.position.set(x, y + MODEL_HEIGHT_M, z);
    this.aircraft.rotation.order = 'YXZ';
    this.aircraft.rotation.set(pitch * RAD, -heading * RAD, -bank * RAD);
    this.model.set({
      flapRatio: lerp(samples[i].flapDeployedRatio ?? samples[i].flapRatio, samples[j].flapDeployedRatio ?? samples[j].flapRatio, f),
      elevatorDeg: lerp(samples[i].elevatorDeg, samples[j].elevatorDeg, f),
      aileronDeg: lerp(samples[i].aileronDeg, samples[j].aileronDeg, f),
      rudderDeg: lerp(samples[i].rudderDeg, samples[j].rudderDeg, f),
      propellerRad: lerp(this.propeller[i], this.propeller[j], f),
    });
    this.surfaceArrows.draw(this.model.surfaces(), show.surfaces, show.surfaceForces);
    this.wind.draw(this.aircraft.position, samples[i], samples[j], f, show.wind);
    const readout = this.forces.draw(this.aircraft, samples[i], samples[j], f, show.forces, show.forceParts) ?? null;

    this.aimCamera(x, y, z, heading);

    this.aircraft.visible = this.view !== 'cockpit';
    this.marker.position.set(x, y + MODEL_HEIGHT_M, z);
    this.marker.visible = this.view === 'free' || (this.view === 'chase' && this.chaseDistance > MARKER_CHASE_DISTANCE);
    faceArrowsToCamera(this.scene, this.renderer, this.camera);
    this.renderer.render(this.scene, this.camera);
    return readout;
  }

  setView(view: ReplayView): void {
    this.view = view;
    this.controls.enabled = view === 'free';
    if (view === 'free') {
      const { x, y, z, radius } = this.center;
      this.camera.up.set(0, 1, 0);
      this.controls.target.set(x, y, z);
      this.camera.position.set(x - radius * 0.7, y + radius * 0.9, z + radius * 1.2);
      this.controls.update();
    }
    this.dirty = true;
  }

  setImagery(imagery: Imagery): void {
    this.map.setImagery(imagery);
    this.dirty = true;
  }

  setTerrain(terrain: boolean): void {
    this.map.setTerrain(terrain);
    this.layTerrain(terrain);
    this.dirty = true;
  }

  /** With terrain the plain ground drops to sea level, and the grid and the path's shadow go: the land shows the height. */
  private layTerrain(terrain: boolean): void {
    this.ground.position.y = terrain ? -this.zeroMslM - 0.3 : -0.3;
    this.grid.visible = !terrain;
    this.path.showShadow(!terrain);
  }

  /** 0 to 1. */
  setMapOpacity(opacity: number): void {
    this.map.setOpacity(opacity);
    this.dirty = true;
  }

  dispose(): void {
    this.resizeObserver.disconnect();
    this.controls.dispose();
    this.map.dispose();
    this.renderer.dispose();
    this.renderer.domElement.remove();
  }

  /** Also loads the map around what the camera sees. */
  private aimCamera(x: number, y: number, z: number, heading: number): void {
    const camera = this.camera;
    if (this.view === 'chase') {
      const h = heading * RAD + this.chaseYaw;
      const flat = Math.cos(this.chasePitch) * this.chaseDistance;
      camera.position.set(x - Math.sin(h) * flat, Math.max(1, y + MODEL_HEIGHT_M + Math.sin(this.chasePitch) * this.chaseDistance), z + Math.cos(h) * flat);
      camera.up.set(0, 1, 0);
      camera.lookAt(x, y + MODEL_HEIGHT_M, z);
    } else if (FIXED_VIEWS[this.view]) {
      const three = this.three;
      const fixed = FIXED_VIEWS[this.view]!;
      const eye = new three.Vector3(...fixed.eye).applyEuler(this.aircraft.rotation).add(this.aircraft.position);
      const target = new three.Vector3(...fixed.target).applyEuler(this.aircraft.rotation).add(this.aircraft.position);
      const up = new three.Vector3(0, 1, 0).applyEuler(this.aircraft.rotation);
      camera.position.copy(eye);
      camera.up.copy(up);
      camera.lookAt(target);
    } else {
      this.controls.update();
    }

    if (this.view === 'free') {
      const target = this.controls.target;
      const distance = camera.position.distanceTo(target);
      this.setHaze(distance);
      this.map.update(target.x, -target.z, distance);
    } else {
      this.setHaze(0);
      this.map.update(x, -z, camera.position.y);
    }
  }

  /** Pushes the haze out to begin well beyond something this far from the camera. */
  private setHaze(distance: number): void {
    const fog = this.scene.fog as THREE_NS.Fog;
    const far = Math.max(FOG_FAR_M, distance * FOG_FAR_PER_DISTANCE);
    if (fog.far === far) return;
    fog.near = Math.max(FOG_NEAR_M, distance * FOG_NEAR_PER_DISTANCE);
    fog.far = far;
    this.camera.far = far * FAR_PER_FOG;
    this.camera.updateProjectionMatrix();
  }

  /** Drag looks around the aircraft, scroll zooms, double-click resets. The camera keeps following the aircraft. */
  private addChaseControls(canvas: HTMLCanvasElement): void {
    canvas.style.touchAction = 'none';
    canvas.addEventListener('pointerdown', (e) => {
      if (this.view !== 'chase') return;
      this.dragging = true;
      canvas.setPointerCapture(e.pointerId);
    });
    canvas.addEventListener('pointermove', (e) => {
      if (!this.dragging) return;
      this.chaseYaw += e.movementX * DRAG_SENSITIVITY;
      this.chasePitch = Math.min(1.5, Math.max(-0.15, this.chasePitch + e.movementY * DRAG_SENSITIVITY));
      this.dirty = true;
    });
    const stop = () => (this.dragging = false);
    canvas.addEventListener('pointerup', stop);
    canvas.addEventListener('pointercancel', stop);
    canvas.addEventListener(
      'wheel',
      (e) => {
        if (this.view !== 'chase') return;
        e.preventDefault();
        this.chaseDistance = Math.min(CHASE_MAX_DISTANCE, Math.max(CHASE_MIN_DISTANCE, this.chaseDistance * (e.deltaY > 0 ? 1.12 : 0.89)));
        this.dirty = true;
      },
      { passive: false },
    );
    canvas.addEventListener('dblclick', () => {
      if (this.view !== 'chase') return;
      this.chaseYaw = 0;
      this.chasePitch = CHASE_PITCH;
      this.chaseDistance = CHASE_DISTANCE;
      this.dirty = true;
    });
  }
}
