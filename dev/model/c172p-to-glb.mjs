// Builds the replay's aircraft model from FlightGear's Cessna 172P (https://github.com/c172p-team/c172p, GPL-2.0-or-later).
//
//   git clone --depth 1 https://github.com/c172p-team/c172p.git <dir>
//   node c172p-to-glb.mjs <dir> [out.glb]
//   LIVERY=<name> picks another paint scheme from the checkout's Models/Liveries (default N301DP).
//
// Keeps the outside of the aircraft only, with each moving surface as its own node placed on its hinge.
// The model comes out as the replay wants it: nose along -Z, Y up, meters, the origin 1.5 m above the wheels
// and near the center of gravity. Needs ImageMagick (`magick`) to shrink the textures.
import { execFileSync } from 'node:child_process';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { parseAc } from './ac3d.mjs';
import { GlbWriter } from './glb.mjs';

const source = process.argv[2];
const out = process.argv[3] ?? join(dirname(fileURLToPath(import.meta.url)), '../../web/projects/replay/public/models/c172p/c172p.glb');
if (!source) throw new Error('Usage: node c172p-to-glb.mjs <c172p checkout> [out.glb]');

const TEXTURE_SIZE = 1024;
const LIVERY = process.env.LIVERY ?? 'N301DP';
/** The replay's origin sits this far above the wheels. */
const ORIGIN_ABOVE_WHEELS_M = 1.5;
/** How far behind FlightGear's origin the center of gravity is taken to be: about a quarter of the wing's chord. */
const CG_BEHIND_ORIGIN_M = 0.3;

/** Not part of the outside of a flying aircraft: the cabin, click areas, tie-downs, covers, light beams. */
const LEFT_OUT = [/^interior$/, /^hotspots$/, /^tiedowns$/, /HotSpot/i, /_interior/, /^glas_/, /^PropellerCowlPlugs$/, /^Propeller\.Fast$/, /^BeaconOffX$/, /^courtesyon/, /^taxilight$/, /^landinglight$/, /^wing_1C$/];

/**
 * The surfaces that move, from Models/c172p.xml, in FlightGear's axes (x aft, y right, z up).
 * Each hinge runs from `from` to `to`, chosen so that a positive (right-handed) turn about it is: trailing edge down
 * for the flaps, ailerons, and elevator, trailing edge left for the rudder, and clockwise seen from the cockpit for
 * the propeller. These are the signs of X-Plane's deflection datarefs. The flaps also slide aft and down as they go.
 */
const MOVING = {
  flaps: { objects: ['flaps'], from: [1.152, -0.53, 0.32], to: [1.152, 0.53, 0.32], downDeg: 30, slide: [0.08, 0, -0.1] },
  aileronLeft: { objects: ['leftaileron'], from: [0.862, -5.464, 0.459], to: [1.158, -2.616, 0.337], upDeg: 20, downDeg: 15 },
  aileronRight: { objects: ['rightaileron'], from: [1.158, 2.616, 0.337], to: [0.862, 5.464, 0.459], upDeg: 20, downDeg: 15 },
  elevatorLeft: { objects: ['elevatorleft'], from: [4.7439, -1.7279, -0.4222], to: [4.87869, -0.135, -0.42222] },
  elevatorRight: { objects: ['elevatorright', 'elevatortrim'], from: [4.87869, 0.135, -0.42222], to: [4.7439, 1.7279, -0.4222] },
  rudder: { objects: ['rudder_1', 'RearNavLight', 'ruddercablelefthinge', 'ruddercablerighthinge'], from: [5.805, -0.013, 1.007], to: [4.918, 0, -0.31] },
  propeller: { objects: ['Propeller', 'Spinner'], from: [-1.96139, 0.00127, -0.0519], to: [-2.96139, 0.00127, -0.0519] },
};

const { materials, world } = parseAc(readFileSync(join(source, 'Models/c172-common.ac'), 'utf8'));

// Every kept object, with its vertices in the model's own axes (x aft, y up, z left).
const objects = [];
const walk = (object, loc) => {
  if (LEFT_OUT.some((pattern) => pattern.test(object.name))) return;
  const at = loc.map((v, k) => v + object.loc[k]);
  if (object.surfaces.length) objects.push({ ...object, vertices: object.vertices.map((v) => v.map((n, k) => n + at[k])) });
  object.kids.forEach((kid) => walk(kid, at));
};
walk(world, [0, 0, 0]);

const wheelBottom = Math.min(...objects.filter((o) => /^(Left|Right)Wheel$/.test(o.name)).flatMap((o) => o.vertices.map((v) => v[1])));
const lift = -ORIGIN_ABOVE_WHEELS_M - wheelBottom;
const fromModel = ([x, y, z]) => [-z, y + lift, x - CG_BEHIND_ORIGIN_M];
const fromFlightGear = ([x, y, z]) => [y, z + lift, x - CG_BEHIND_ORIGIN_M];
const sub = (a, b) => a.map((v, k) => v - b[k]);
const cross = (a, b) => [a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0]];
const unit = (a) => {
  const length = Math.hypot(...a) || 1;
  return a.map((v) => v / length);
};
const round = (v) => Math.round(v * 1e5) / 1e5;

const glb = new GlbWriter({
  generator: 'Positive Rate dev/model/c172p-to-glb.mjs',
  copyright: 'Cessna 172P by the FlightGear c172p team, https://github.com/c172p-team/c172p, GPL-2.0-or-later',
  extras: { livery: LIVERY },
});

const materialIndexes = new Map();
const textureIndexes = new Map();
const texture = (file) => {
  if (!textureIndexes.has(file)) {
    const painted = join(source, 'Models/Liveries', LIVERY, file);
    const jpeg = execFileSync('magick', [existsSync(painted) ? painted : join(source, 'Models', file), '-alpha', 'off', '-resize', `${TEXTURE_SIZE}x${TEXTURE_SIZE}`, '-quality', '85', 'jpg:-'], { maxBuffer: 1 << 26 });
    textureIndexes.set(file, glb.image(jpeg, 'image/jpeg'));
  }
  return textureIndexes.get(file);
};
const TEXTURES = ['fuselage.png', 'wing.png', 'tail.png'];
/** AC3D marks a surface that is seen from both sides with this bit. */
const TWO_SIDED = 0x20;
/**
 * Closed shapes that the model marks two-sided all the same. Their skins lie back to back (the top of a flap against
 * the wing above it, the two faces of a thin trailing edge), and drawn from both sides the hidden one flickers through.
 */
const ONE_SIDED = /^(wing_center|flaps)$/;
/** The glTF material for a surface of an object: its texture, or a plain color where the model has none worth keeping. */
const materialFor = (object, surface) => {
  const ac = materials[surface.material];
  const glass = /glass/i.test(ac.name);
  const textured = !glass && ac.name !== 'jet-black' && TEXTURES.includes(object.texture);
  const doubleSided = glass || ((surface.flags & TWO_SIDED) !== 0 && !ONE_SIDED.test(object.name));
  const name = glass ? 'glass' : textured ? object.texture.replace('.png', '') : ac.name;
  const key = `${name}${doubleSided ? ' two-sided' : ''}`;
  if (!materialIndexes.has(key)) {
    const pbr = { metallicFactor: 0, roughnessFactor: 0.6 };
    const material = { name: key, doubleSided, pbrMetallicRoughness: pbr };
    if (glass) {
      // The cabin is left out, so the windows are dark.
      pbr.baseColorFactor = [0.07, 0.1, 0.13, 0.88];
      pbr.roughnessFactor = 0.15;
      material.alphaMode = 'BLEND';
    } else if (textured) pbr.baseColorTexture = { index: texture(object.texture) };
    else pbr.baseColorFactor = [...ac.rgb, 1];
    materialIndexes.set(key, glb.material(material));
  }
  return materialIndexes.get(key);
};

/** Triangles of a set of objects, grouped by material, with normals smoothed across edges flatter than each object's crease angle. */
const primitivesOf = (parts, origin) => {
  const byMaterial = new Map();
  for (const object of parts) {
    const points = object.vertices.map((v) => sub(fromModel(v), origin));
    const faces = object.surfaces
      .filter((s) => (s.flags & 0xf) === 0 && s.refs.length >= 3)
      .map((s) => {
        // Newell's method: the normal of a polygon that need not be flat.
        const normal = [0, 0, 0];
        s.refs.forEach(([i], n) => {
          const a = points[i];
          const b = points[s.refs[(n + 1) % s.refs.length][0]];
          normal[0] += (a[1] - b[1]) * (a[2] + b[2]);
          normal[1] += (a[2] - b[2]) * (a[0] + b[0]);
          normal[2] += (a[0] - b[0]) * (a[1] + b[1]);
        });
        return { surface: s, normal: unit(normal), weight: Math.hypot(...normal) };
      });
    const around = new Map();
    faces.forEach((face) => face.surface.refs.forEach(([i]) => (around.get(i) ?? around.set(i, []).get(i)).push(face)));
    const flatEnough = Math.cos((Math.min(object.crease, 180) * Math.PI) / 180) - 1e-6;

    for (const face of faces) {
      const material = materialFor(object, face.surface);
      const primitive = byMaterial.get(material) ?? byMaterial.set(material, { material, positions: [], normals: [], uvs: [], indices: [], seen: new Map() }).get(material);
      const corners = face.surface.refs.map(([i, u, v]) => {
        const normal = [0, 0, 0];
        for (const other of around.get(i)) {
          if (other.normal[0] * face.normal[0] + other.normal[1] * face.normal[1] + other.normal[2] * face.normal[2] >= flatEnough) other.normal.forEach((n, k) => (normal[k] += n * other.weight));
        }
        const values = [...points[i], ...unit(normal), u, 1 - v].map(round);
        const key = values.join(',');
        if (!primitive.seen.has(key)) {
          primitive.seen.set(key, primitive.positions.length / 3);
          primitive.positions.push(...values.slice(0, 3));
          primitive.normals.push(...values.slice(3, 6));
          primitive.uvs.push(...values.slice(6));
        }
        return primitive.seen.get(key);
      });
      for (let n = 1; n < corners.length - 1; n++) primitive.indices.push(corners[0], corners[n], corners[n + 1]);
    }
  }
  return [...byMaterial.values()].filter((p) => p.indices.length);
};

const root = glb.node({ name: 'c172p' });
const moving = new Set(Object.values(MOVING).flatMap((m) => m.objects));
glb.node({ name: 'body', mesh: glb.mesh('body', primitivesOf(objects.filter((o) => !moving.has(o.name)), [0, 0, 0])) }, root);

for (const [name, part] of Object.entries(MOVING)) {
  const parts = objects.filter((o) => part.objects.includes(o.name));
  if (parts.length !== part.objects.length) throw new Error(`${name}: the model no longer has ${part.objects.join(', ')}`);
  const hinge = fromFlightGear(part.from);
  const extras = { axis: unit(sub(fromFlightGear(part.to), hinge)).map(round) };
  for (const key of ['upDeg', 'downDeg']) if (part[key]) extras[key] = part[key];
  if (part.slide) extras.slide = sub(fromFlightGear(part.slide), fromFlightGear([0, 0, 0])).map(round);
  glb.node({ name, translation: hinge.map(round), mesh: glb.mesh(name, primitivesOf(parts, hinge)), extras }, root);
}

const bytes = glb.bytes();
writeFileSync(out, bytes);
console.log(`${out}: ${(bytes.length / 1024).toFixed(0)} kB, ${objects.length} objects`);
