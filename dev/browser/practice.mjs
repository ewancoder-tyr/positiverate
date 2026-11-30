// Taxis the precision practice drills on a temporary school, with a made-up aircraft that goes exactly where it is told,
// and screenshots what the student sees: the Practice page before and after, a drill being taxied, its debrief, and the score on Home.
// Start the school first, on its own data folder and without the connector:
//   dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:4311 --Storage:DataDir=<tmp> --Connector:Enabled=false
// node practice.mjs <outDir>
import puppeteer from 'puppeteer-core';
import { mkdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { pretendStudent } from './student.mjs';

const BASE = process.env.BASE ?? 'http://localhost:4311';
const out = process.argv[2];
mkdirSync(out, { recursive: true });

const first = JSON.parse(gunzipSync(readFileSync(new URL('../../tests/fixtures/recordings/ground-check-1.jsonl.gz', import.meta.url))).toString().split('\n')[0]);
const socket = new WebSocket(BASE.replace('http', 'ws') + '/ingest');
await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
socket.send(JSON.stringify({ type: 'hello', protocolVersion: 2, source: 'practice.mjs', aircraft: 'Cessna 172 (made up)' }));

const KT = 0.514444;
const at = { t: first.simTimeS, east: 0, north: 0, heading: 90, kt: 0 };

/** Some seconds toward a speed, by `rate` knots a second, turning at `turn` degrees a second, with whatever else the moment needs. */
async function drive(seconds, kt, { turn = 0, rate = 100, ...controls } = {}) {
  for (let i = 0; i < Math.round(seconds * 10); i++) {
    at.t += 0.1;
    at.kt += Math.max(-rate * 0.1, Math.min(rate * 0.1, kt - at.kt));
    at.heading = (at.heading + turn * 0.1 + 360) % 360;
    at.east += at.kt * KT * 0.1 * Math.sin((at.heading * Math.PI) / 180);
    at.north += at.kt * KT * 0.1 * Math.cos((at.heading * Math.PI) / 180);
    socket.send(JSON.stringify({ type: 'sample', sample: {
      ...first, simTimeS: at.t, latitudeDeg: 40 + at.north / 111320, longitudeDeg: -100 + at.east / (111320 * Math.cos((40 * Math.PI) / 180)),
      headingDegMag: at.heading, headingDegTrue: at.heading, groundSpeedKt: at.kt, airspeedKt: at.kt, pitchDeg: 0, bankDeg: 0,
      leftBrakeRatio: 0, rightBrakeRatio: 0, rudderPedalRatio: 0, throttleRatio: 0.25, parkingBrakeRatio: 0, engineRpm: 1000,
      onGround: true, paused: false, simRate: 1, centerlineOffsetM: null, ...controls,
    } }));
  }
  await new Promise((r) => setTimeout(r, 400));
}
const stop = (seconds = 4) => drive(seconds, 0, { throttleRatio: 0 });

/** Up to a speed, then braked to a stop at a rate, with each foot's pressure and a swing of the nose. */
async function brakedStop(fromKt, lossKtS, left, right, swing = 0, pause = async () => {}) {
  await drive(fromKt / 3 + 2, fromKt + 1, { rate: 3, throttleRatio: 0.6 });
  await drive((fromKt + 1) / lossKtS / 2, (fromKt + 1) / 2, { rate: lossKtS, turn: swing, leftBrakeRatio: left, rightBrakeRatio: right, throttleRatio: 0 });
  await pause();
  await drive((fromKt + 1) / lossKtS / 2, 0, { rate: lossKtS, turn: swing, leftBrakeRatio: left, rightBrakeRatio: right, throttleRatio: 0 });
  await stop();
}

/** A turn through 180° each way at 2 knots, on a circle of this radius. */
async function turnAround(radiusM, pause = async () => {}) {
  const rate = ((2 * KT) / radiusM) * (180 / Math.PI);
  await stop();
  await drive(90 / rate, 2, { turn: -rate, leftBrakeRatio: 0.3, rudderPedalRatio: -1 });
  await pause();
  await drive(90 / rate + 0.5, 2, { turn: -rate, leftBrakeRatio: 0.3, rudderPedalRatio: -1 });
  await stop();
  await drive(180 / rate + 0.5, 2, { turn: rate, rightBrakeRatio: 0.3, rudderPedalRatio: 1 });
  await stop();
}

const post = (path, body) => fetch(BASE + path, { method: 'POST', headers: { 'content-type': 'application/json', origin: BASE }, body: JSON.stringify(body ?? {}) })
  .then(async (r) => (r.ok ? (r.status === 204 ? null : r.json()) : Promise.reject(new Error(`${path}: ${r.status} ${await r.text()}`))));

const browser = await puppeteer.launch({ executablePath: '/usr/bin/chromium', headless: true, args: ['--no-sandbox'] });
const problems = [];
async function shot(name, path, width = 1300) {
  const context = await browser.createBrowserContext();
  const page = await context.newPage();
  page.on('console', (m) => { if (m.type() === 'error') problems.push(`${name}: ${m.text()}`); });
  await page.setViewport({ width, height: 900 });
  await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false } });
  await page.goto(BASE + path);
  await page.waitForSelector('main > :not(router-outlet)');
  await page.evaluate(() => document.fonts.ready);
  await new Promise((r) => setTimeout(r, 1500));
  if (await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)) problems.push(`${name}: scrolls sideways`);
  await page.screenshot({ path: `${out}/${name}.png`, fullPage: true });
  await context.close();
}

await stop(1);
await shot('1-practice-empty', '/practice');
await shot('1-practice-empty-phone', '/practice', 390);
await shot('1-home-empty', '/');
await shot('2-lesson-braking', '/exercises/braking');
await shot('2-lesson-taxi', '/exercises/taxi-patterns');
await shot('2-graded-taxi', '/exercises/taxi-patterns/graded');

const braking = await post('/api/courses/positive-rate-ppl/exercises/braking/attempts', { partId: 'gentle' });
await brakedStop(20, 2, 0.45, 0.3, -0.5, async () => {
  await shot('3-braking-lesson', '/exercises/braking');
  await shot('3-braking-fly', '/fly', 520);
});
await shot('4-gentle-swerved', '/exercises/braking');
await post(`/api/attempts/${braking.id}/new-try`, { partId: 'gentle' });
await brakedStop(20, 2, 0.3, 0.3);
await post(`/api/attempts/${braking.id}/new-try`, { partId: 'firm' });
await brakedStop(30, 5, 0.85, 0.8);
await post(`/api/attempts/${braking.id}/finish`);
await shot('5-debrief-braking', `/attempts/${braking.id}`);

const taxi = await post('/api/courses/positive-rate-ppl/exercises/taxi-patterns/attempts', { partId: 'pivot' });
await turnAround(4.5, async () => {
  await shot('6-pivot-lesson', '/exercises/taxi-patterns');
  await shot('6-pivot-fly', '/fly', 520);
});
await post(`/api/attempts/${taxi.id}/finish`);
await shot('7-debrief-pivot', `/attempts/${taxi.id}`);

await shot('8-practice', '/practice');
await shot('8-practice-phone', '/practice', 390);
await shot('8-home', '/');
await shot('8-home-phone', '/', 390);
console.log(JSON.stringify(await (await fetch(BASE + '/api/courses/positive-rate-ppl/practice')).json(), null, 1));
console.log(problems.length ? problems.join('\n') : 'No console errors, nothing scrolls sideways.');
await browser.close();
socket.close();
