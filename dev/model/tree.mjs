import { readFileSync } from 'node:fs';
import { parseAc } from './ac3d.mjs';
const { world, materials } = parseAc(readFileSync(process.argv[2], 'utf8'));
const show = (o, depth) => {
  const mats = [...new Set(o.surfaces.map((s) => materials[s.material].name))].join(',');
  let lo = [1e9, 1e9, 1e9], hi = [-1e9, -1e9, -1e9];
  for (const v of o.vertices) for (let k = 0; k < 3; k++) { lo[k] = Math.min(lo[k], v[k] + o.loc[k]); hi[k] = Math.max(hi[k], v[k] + o.loc[k]); }
  const box = o.vertices.length ? `[${lo.map((n) => n.toFixed(1))}]..[${hi.map((n) => n.toFixed(1))}]` : '';
  console.log(`${'  '.repeat(depth)}${o.name} ${o.type} v${o.vertices.length} s${o.surfaces.length} ${o.texture ?? ''} ${mats} loc[${o.loc}] ${box}`);
  o.kids.forEach((k) => show(k, depth + 1));
};
show(world, 0);
