// node diff.mjs <before> <after> <outDir>: lists the screenshots that differ and writes a picture of where.
import { PNG } from 'pngjs';
import pixelmatch from 'pixelmatch';
import { readFileSync, readdirSync, writeFileSync, mkdirSync, existsSync } from 'node:fs';
const [a, b, out] = process.argv.slice(2);
mkdirSync(out, { recursive: true });
let same = 0; const diff = [];
for (const f of readdirSync(a).filter((f) => f.endsWith('.png'))) {
  if (!existsSync(`${b}/${f}`)) { diff.push(`${f}: missing after`); continue; }
  const x = PNG.sync.read(readFileSync(`${a}/${f}`)), y = PNG.sync.read(readFileSync(`${b}/${f}`));
  if (x.width !== y.width || x.height !== y.height) { diff.push(`${f}: size ${x.width}x${x.height} -> ${y.width}x${y.height}`); continue; }
  const d = new PNG({ width: x.width, height: x.height });
  const n = pixelmatch(x.data, y.data, d.data, x.width, x.height, { threshold: 0.1 });
  if (n === 0) { same++; continue; }
  let top = x.height, bottom = 0;
  for (let i = 0; i < x.height; i++) for (let j = 0; j < x.width; j++) { const k = (i * x.width + j) * 4; if (x.data[k] !== y.data[k] || x.data[k + 1] !== y.data[k + 1] || x.data[k + 2] !== y.data[k + 2]) { top = Math.min(top, i); bottom = Math.max(bottom, i); break; } }
  diff.push(`${f}: ${n} px differ, rows ${top}-${bottom}`);
  writeFileSync(`${out}/${f}`, PNG.sync.write(d));
}
console.log(`same ${same}, different ${diff.length}`); console.log(diff.join('\n'));
