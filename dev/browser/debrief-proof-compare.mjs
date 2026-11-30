// Compares two folders written by debrief-proof.mjs, leaving out what differs between two runs of the same build:
// the hashed names of the built files, and the order the browser asks for those files in (it loads them side by side).
//   node debrief-proof-compare.mjs <one> <other>
// Compared exactly: every readout, mark, and chart drawing; the school's API requests in order; the built files, the terrain tiles,
// and the addresses asked of the internet as lists without order. The canvas pictures may differ by less than one pixel in all
// (ImageMagick's absolute error under 1), which the same build does to itself in a few pictures of some hundreds.
import { readdirSync, readFileSync } from 'node:fs';
import { spawnSync } from 'node:child_process';

const [one, other] = process.argv.slice(2);
const unhashed = (r) => r.replace(/(chunk|main|styles)-[A-Za-z0-9_-]{8}\.(js|css)/g, '$1-X.$2');
const api = (requests) => requests.filter((r) => r.includes(' /api/') && !r.includes('/api/terrain/'));
// The pretend student answers /api/courses itself and at once, so where it falls among the others is the tool's doing.
const ordered = (requests) => api(requests).filter((r) => !/ \/api\/courses \d+$/.test(r));
const files = (requests) => requests.filter((r) => !r.includes(' /api/')).map(unhashed).sort();
const same = (a, b) => JSON.stringify(a) === JSON.stringify(b);

let compared = 0;
const differences = [];
const note = (where, what) => differences.push(`${where}: ${what}`);

for (const dir of ['plain', 'full', 'recordings']) {
  const names = readdirSync(`${one}/${dir}`);
  const others = readdirSync(`${other}/${dir}`);
  if (!same(names, others)) note(dir, `not the same files (${names.length} and ${others.length})`);
  for (const name of names.filter((n) => others.includes(n))) {
    compared++;
    const where = `${dir}/${name}`;
    if (name.endsWith('.png')) {
      if (readFileSync(`${one}/${where}`).equals(readFileSync(`${other}/${where}`))) continue;
      // ImageMagick writes the count to its error stream and ends with 1 when the pictures differ at all.
      const compare = spawnSync('magick', ['compare', '-metric', 'AE', `${one}/${where}`, `${other}/${where}`, 'null:']);
      const error = `${compare.stdout}${compare.stderr}`;
      const pixels = parseFloat(error);
      if (!(pixels < 1)) note(where, `the pictures differ by ${error.trim()}`);
      else console.log(`${where}: under one pixel (${pixels})`);
      continue;
    }
    const a = JSON.parse(readFileSync(`${one}/${where}`));
    const b = JSON.parse(readFileSync(`${other}/${where}`));
    for (const key of new Set([...Object.keys(a), ...Object.keys(b)])) {
      if (key === 'requests' || key === 'school') {
        if (!same(ordered(a[key]), ordered(b[key]))) note(where, `the API requests or their order differ:\n  ${ordered(a[key]).join('\n  ')}\n  and\n  ${ordered(b[key]).join('\n  ')}`);
        if (!same(api(a[key]).sort(), api(b[key]).sort())) note(where, 'the API requests differ');
        if (!same(files(a[key]), files(b[key]))) note(where, 'the built files asked for differ');
      } else if (!same(a[key], b[key])) note(where, `${key} differs`);
    }
  }
}
console.log(`${compared} files compared, ${differences.length} differences`);
console.log(differences.join('\n'));
process.exit(differences.length ? 1 : 0);
