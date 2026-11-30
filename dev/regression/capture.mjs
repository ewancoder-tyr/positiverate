// Asks a school every reading endpoint of the debrief, the charts, the replay, the comparison, the logbook, and the terrain, for every
// recording in its database, and writes each answer (status, type, caching, length, hash; the body when small) into a folder.
// Two folders taken from two builds on copies of the same data folder are compared with `diff -r` (dev/regression/README.md).
//   BASE=http://localhost:<port> node dev/regression/capture.mjs <data folder>/school.db <out folder>
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { mkdirSync, writeFileSync } from 'node:fs';
const BASE = process.env.BASE;
const [db, out] = process.argv.slice(2);
mkdirSync(out + '/bodies', { recursive: true });
const rows = JSON.parse(execFileSync('sqlite3', ['-readonly', '-json', db, 'select id, course_id, exercise_id from attempts order by id']).toString() || '[]');
const lines = [];
const get = async (path) => {
  const r = await fetch(BASE + path);
  const body = Buffer.from(await r.arrayBuffer());
  const hash = createHash('sha256').update(body).digest('hex');
  lines.push(`${path}\t${r.status}\t${r.headers.get('content-type') ?? ''}\t${r.headers.get('cache-control') ?? ''}\t${body.length}\t${hash}`);
  if (body.length < 300_000) writeFileSync(`${out}/bodies/${path.replace(/[^A-Za-z0-9.=-]/g, '_')}`, body);
  return body;
};
const fields = ['altitudeFtMsl', 'airspeedKt', 'pitchDeg', 'windVectorXMs', 'elevatorDeg', 'simRate', 'noSuchField'];
const tiles = new Set();
for (const a of rows) {
  await get(`/api/attempts/${a.id}`);
  const replay = await get(`/api/attempts/${a.id}/replay`);
  for (const f of fields) await get(`/api/attempts/${a.id}/series?field=${f}`);
  try {
    const first = JSON.parse(replay.toString())[0];
    if (first) for (const z of [8, 10, 12, 15]) {
      const n = 2 ** z, x = Math.floor((first.longitudeDeg + 180) / 360 * n), lat = first.latitudeDeg * Math.PI / 180;
      const y = Math.floor((1 - Math.log(Math.tan(lat) + 1 / Math.cos(lat)) / Math.PI) / 2 * n);
      tiles.add(`${z}/${x}/${y}`); tiles.add(`${z}/${x + 1}/${y}`);
    }
  } catch { /* not a list */ }
}
await get('/api/attempts/nosuchattempt'); await get('/api/attempts/nosuchattempt/replay');
const exercises = [...new Set(rows.map((a) => `${a.course_id}/exercises/${a.exercise_id}`))].sort();
for (const e of exercises) { await get(`/api/courses/${e}/attempts`); await get(`/api/courses/${e}/compare`); }
for (const t of [...tiles].sort()) await get(`/api/terrain/${t}.png`);
for (const t of ['6/10/24', '10/0/0', '10/163/99999', '23/1/1']) await get(`/api/terrain/${t}.png`);
for (const p of ['/api/logbook', '/api/logbook', '/api/courses', '/api/courses/positive-rate-ppl/practice', '/api/courses/positive-rate-ppl/mastery', '/api/live', '/api/engine', '/api/profile']) await get(p);
writeFileSync(out + '/answers.tsv', lines.join('\n') + '\n');
console.log(lines.length, 'answers');
