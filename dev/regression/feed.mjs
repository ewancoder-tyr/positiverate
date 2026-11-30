// Feeds every fixture recording to a temporary school, as a connector and a student would: one flight and one recording each,
// Controls as one recording continued three times, and one recording with a second try.
//   BASE=http://localhost:<port> node dev/regression/feed.mjs <checkout>
// Never the real school: it writes flights and recordings.
import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
const BASE = process.env.BASE;
const repo = process.argv[2];
const index = JSON.parse(readFileSync(`${repo}/tests/fixtures/recordings/index.json`));
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const live = () => fetch(BASE + '/api/live').then((r) => r.json());
const post = async (path, body = {}) => {
  const r = await fetch(BASE + path, { method: 'POST', headers: { 'content-type': 'application/json', origin: BASE }, body: JSON.stringify(body) });
  if (!r.ok) throw new Error(`${path}: ${r.status} ${await r.text()}`);
  return r.status === 204 ? null : r.json();
};
const until = async (test) => { for (let i = 0; i < 2000; i++) { if (await test()) return; await sleep(20); } throw new Error('timeout'); };
// A fixture names its course when its exercise is not in the first of ours (tests/fixtures/recordings/index.json).
const exercises = (f) => `/api/courses/${f.course ?? 'positive-rate-ppl'}/exercises/`;
// A fixture of a course this school has not got (one kept in drafts/) is passed over: there is nothing to record it against.
const installed = new Set((await fetch(BASE + '/api/courses').then((r) => r.json())).courses.map((c) => c.manifest.id));
let controls = null;
for (const f of index) {
  if (!installed.has(f.course ?? 'positive-rate-ppl')) { console.log(f.name, 'skipped: no course', f.course); continue; }
  const samples = gunzipSync(readFileSync(`${repo}/tests/fixtures/recordings/${f.name}.jsonl.gz`)).toString().split('\n').filter(Boolean).map((l) => JSON.parse(l));
  const socket = new WebSocket(BASE.replace('http', 'ws') + '/ingest');
  await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
  socket.send(JSON.stringify({ type: 'hello', protocolVersion: 2, source: 'feed.mjs', aircraft: 'Cessna 172 fixture' }));
  const send = (sample) => socket.send(JSON.stringify({ type: 'sample', sample }));
  send(samples[0]);
  await until(async () => (await live()).simTimeS >= samples[0].simTimeS);
  let id;
  // The recordings of Controls are made one recording continued three times, to have several sittings.
  if (f.exerciseId === 'controls' && controls && ['ailerons-1', 'rudder-1', 'coordinated-rolling-1'].includes(f.name)) id = (await post(`/api/attempts/${controls}/resume`, { partId: f.part })).id;
  else id = (await post(`${exercises(f)}${f.exerciseId}/attempts`, f.part ? { partId: f.part } : {})).id;
  if (f.name === 'elevator-1') controls = id;
  const half = Math.floor(samples.length / 2);
  for (let i = 1; i < samples.length; i++) {
    send(samples[i]);
    // One recording gets a second try in the middle, pressed by the student.
    if (f.name === 'climb-1' && i === half) { await until(async () => (await live()).simTimeS >= samples[i].simTimeS); await post(`/api/attempts/${id}/new-try`, {}); }
  }
  await until(async () => (await live()).simTimeS >= samples.at(-1).simTimeS);
  const l = await live();
  if (l.attempt) await post(`/api/attempts/${id}/finish`);
  socket.close();
  await until(async () => !(await live()).connected);
  console.log(f.name, id);
}
