import type * as THREE_NS from 'three';
import { ReplaySample } from './replay-sample';
import { Placed, RAD } from './flight-path';

const DEFAULT_RUNWAY_M = 1000;
const RUNWAY_WIDTH_M = 30;

/** Works out where the runway lies by comparing world positions with the recorded runway-relative ones. */
export function addRunway(THREE: typeof THREE_NS, scene: THREE_NS.Scene, samples: ReplaySample[], placed: Placed[]): void {
  const name = [...samples].reverse().find((s) => s.runwayName)?.runwayName;
  if (!name) return;

  const indexes = samples.flatMap((s, i) => (s.runwayName === name && s.centerlineOffsetM !== undefined && s.centerlineOffsetM !== null && s.runwayAlongM !== undefined && s.runwayAlongM !== null ? [i] : []));
  if (indexes.length < 2) return;

  // Best-fit rotation between world positions and runway-relative positions, over the whole flight.
  const mean = (pick: (i: number) => number) => indexes.reduce((sum, i) => sum + pick(i), 0) / indexes.length;
  const meanE = mean((i) => placed[i].e);
  const meanN = mean((i) => placed[i].n);
  const meanCl = mean((i) => samples[i].centerlineOffsetM!);
  const meanAlong = mean((i) => samples[i].runwayAlongM!);
  let sine = 0;
  let cosine = 0;
  for (const i of indexes) {
    const e = placed[i].e - meanE;
    const n = placed[i].n - meanN;
    const cl = samples[i].centerlineOffsetM! - meanCl;
    const along = samples[i].runwayAlongM! - meanAlong;
    sine += e * along - n * cl;
    cosine += e * cl + n * along;
  }
  const last = indexes[indexes.length - 1];
  const heading = Math.hypot(sine, cosine) > 1 ? Math.atan2(sine, cosine) : (samples[last].headingDegTrue ?? 0) * RAD;

  const thresholdE = meanE - meanCl * Math.cos(heading) - meanAlong * Math.sin(heading);
  const thresholdN = meanN + meanCl * Math.sin(heading) - meanAlong * Math.cos(heading);
  const length = samples[last].runwayLengthM ?? DEFAULT_RUNWAY_M;

  // Drawn after the map, ignoring depth: terrain heights near an airport can be a few meters off the sim's,
  // which would bury the runway. The aircraft is drawn later still, so it sits on top.
  const group = new THREE.Group();
  group.position.set(thresholdE, 0, -thresholdN);
  group.rotation.y = -heading;

  const surface = new THREE.Mesh(new THREE.PlaneGeometry(RUNWAY_WIDTH_M, length), new THREE.MeshLambertMaterial({ color: '#33383c', depthTest: false, depthWrite: false }));
  surface.renderOrder = -2;
  surface.rotation.x = -Math.PI / 2;
  surface.position.set(0, 0.05, -length / 2);
  group.add(surface);

  const white = new THREE.MeshBasicMaterial({ color: '#f2f2f2', depthTest: false, depthWrite: false });
  for (let d = 40; d < length - 40; d += 60) {
    const dash = new THREE.Mesh(new THREE.PlaneGeometry(1, 30), white);
    dash.rotation.x = -Math.PI / 2;
    dash.position.set(0, 0.1, -d);
    dash.renderOrder = -1;
    group.add(dash);
  }
  for (const side of [-1, 1]) {
    const marker = new THREE.Mesh(new THREE.PlaneGeometry(6, 45), white);
    marker.rotation.x = -Math.PI / 2;
    marker.position.set(side * 7, 0.1, -305);
    marker.renderOrder = -1;
    group.add(marker);
  }
  for (let x = -12; x <= 12; x += 4) {
    const bar = new THREE.Mesh(new THREE.PlaneGeometry(2, 30), white);
    bar.rotation.x = -Math.PI / 2;
    bar.position.set(x, 0.1, -18);
    bar.renderOrder = -1;
    group.add(bar);
  }
  scene.add(group);
}

/** A dot that stays the same size on screen, so the aircraft can be found from far away. */
export function makeMarker(THREE: typeof THREE_NS): THREE_NS.Sprite {
  const canvas = document.createElement('canvas');
  canvas.width = canvas.height = 64;
  const c = canvas.getContext('2d')!;
  c.beginPath();
  c.arc(32, 32, 26, 0, Math.PI * 2);
  c.fillStyle = '#f4b942';
  c.fill();
  c.lineWidth = 6;
  c.strokeStyle = '#15191c';
  c.stroke();
  const sprite = new THREE.Sprite(new THREE.SpriteMaterial({ map: new THREE.CanvasTexture(canvas), depthTest: false, sizeAttenuation: false }));
  sprite.scale.set(0.035, 0.035, 1);
  sprite.renderOrder = 10;
  return sprite;
}

/** Stand-in until the real model loads. Nose along -Z. */
export function makeAircraft(THREE: typeof THREE_NS): THREE_NS.Group {
  const group = new THREE.Group();
  const white = new THREE.MeshLambertMaterial({ color: '#f4f5f6' });
  const stripe = new THREE.MeshLambertMaterial({ color: '#d1502f' });
  const dark = new THREE.MeshLambertMaterial({ color: '#2a3238' });
  const add = (w: number, h: number, d: number, x: number, y: number, z: number, m: THREE_NS.Material) => {
    const mesh = new THREE.Mesh(new THREE.BoxGeometry(w, h, d), m);
    mesh.position.set(x, y, z);
    group.add(mesh);
    return mesh;
  };
  add(1.1, 1.3, 3.2, 0, 0, -0.9, white);
  add(0.5, 0.7, 3.8, 0, 0.15, 2.5, white);
  add(1.14, 0.12, 8.2, 0, -0.2, 0.2, stripe).scale.z = 0.62;
  add(0.95, 0.6, 1.4, 0, 0.75, -0.6, dark);
  add(11, 0.14, 1.5, 0, 1.15, -0.5, white);
  add(3.4, 0.08, 0.9, 0, 0.3, 4.1, white);
  add(0.1, 1.6, 1.1, 0, 1.05, 4.1, stripe);
  add(1.9, 0.08, 0.14, 0, 0, -2.65, dark);
  add(0.12, 1.1, 0.2, -1.2, -0.75, 0.1, dark);
  add(0.12, 1.1, 0.2, 1.2, -0.75, 0.1, dark);
  add(0.2, 0.5, 0.5, -1.2, -1.3, 0.1, dark);
  add(0.2, 0.5, 0.5, 1.2, -1.3, 0.1, dark);
  add(0.2, 0.5, 0.5, 0, -1.3, -2.1, dark);
  add(0.1, 0.9, 0.16, 0, -0.85, -2.1, dark);
  return group;
}
