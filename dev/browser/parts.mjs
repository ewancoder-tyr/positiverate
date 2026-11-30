// Flies an exercise that is flown in parts on a temporary school, with made-up telemetry, and screenshots each moment the student sees:
// a part passed, the wait before the next one, a part not passed, the debrief, and the recording continued on another flight.
// Start the school first, on its own data folder and without the connector:
//   dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:4311 --Storage:DataDir=<tmp> --Connector:Enabled=false
// node parts.mjs <outDir>
import puppeteer from 'puppeteer-core';
import { mkdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { pretendStudent } from './student.mjs';

const BASE = process.env.BASE ?? 'http://localhost:4311';
const out = process.argv[2];
mkdirSync(out, { recursive: true });

const first = JSON.parse(gunzipSync(readFileSync(new URL('../../tests/fixtures/recordings/straight-level-1.jsonl.gz', import.meta.url))).toString().split('\n')[0]);
let t = first.simTimeS;
const socket = new WebSocket(BASE.replace('http', 'ws') + '/ingest');
await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
socket.send(JSON.stringify({ type: 'hello', protocolVersion: 2, source: 'parts.mjs', aircraft: 'Cessna 172 (made up)' }));

/** Level cruise for some seconds, with each sample changed by what the moment needs. */
async function fly(seconds, change = () => ({})) {
  for (let i = 0; i < seconds * 10; i++) {
    t += 0.1;
    socket.send(JSON.stringify({ type: 'sample', sample: {
      ...first, simTimeS: t, airspeedKt: 100, verticalSpeedFpm: 0, pitchDeg: 2, bankDeg: 0, slipDeg: 0, betaDeg: 0, engineRpm: 2300, throttleRatio: 0.7,
      rudderPedalRatio: 0, onGround: false, paused: false, simRate: 1, ...change(i / 10),
    } }));
  }
  await new Promise((r) => setTimeout(r, 400));
}

/** A press for another try. A try that the school has just started automatically has no sample yet and refuses the press, so one second is flown first. */
const newTry = async (id, body) => { await fly(1); return post(`/api/attempts/${id}/new-try`, body); };

const post = (path, body) => fetch(BASE + path, { method: 'POST', headers: { 'content-type': 'application/json', origin: BASE }, body: JSON.stringify(body ?? {}) })
  .then(async (r) => (r.ok ? (r.status === 204 ? null : r.json()) : Promise.reject(new Error(`${path}: ${r.status} ${await r.text()}`))));

/** A roll each way to the bank given, held for a while, with the ball where the test wants it. */
async function rolls(bank, slip) {
  await fly(12);
  await fly(11);
  for (const side of [1, -1]) await fly(9, (s) => ({ bankDeg: side * Math.min(bank, s * 12), slipDeg: slip }));
  await fly(5);
}

const browser = await puppeteer.launch({ executablePath: '/usr/bin/chromium', headless: true, args: ['--no-sandbox'] });
async function shot(name, path, width = 1300) {
  const context = await browser.createBrowserContext();
  const page = await context.newPage();
  await page.setViewport({ width, height: 900 });
  await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false } });
  await page.goto(BASE + path);
  await page.waitForSelector('main > :not(router-outlet)');
  await page.evaluate(() => document.fonts.ready);
  await new Promise((r) => setTimeout(r, 1500));
  await page.screenshot({ path: `${out}/${name}.png`, fullPage: true });
  await context.close();
}

await fly(1);
await shot('1-before', '/exercises/controls');
const { id } = await post('/api/courses/positive-rate-ppl/exercises/controls/attempts', { partId: 'together' });
await fly(6);
await shot('2-flying-lesson', '/exercises/controls');
await shot('2-flying-fly', '/fly', 520);
await rolls(16, 0.4);
await shot('3-passed-lesson', '/exercises/controls');
await shot('3-passed-fly', '/fly', 520);
await fly(20, (s) => ({ bankDeg: 25 }));
await newTry(id, {});
await rolls(16, 2);
await shot('4-failed-lesson', '/exercises/controls');
await shot('4-failed-fly', '/fly', 520);
await newTry(id, { partId: 'rudder' });
await fly(8);
await shot('5-next-part-lesson', '/exercises/controls');
await post(`/api/attempts/${id}/finish`);
await shot('6-debrief', `/attempts/${id}`);
await shot('7-after-lesson', '/exercises/controls');
await shot('7-graded', '/exercises/controls/graded');
await shot('7-recordings', '/exercises/controls/recordings');

// Continue the recording on another flight, as after restarting the sim, through the lesson page's own button.
socket.close();
await new Promise((r) => setTimeout(r, 1500));
const second = new WebSocket(BASE.replace('http', 'ws') + '/ingest');
await new Promise((resolve, reject) => { second.onopen = resolve; second.onerror = reject; });
second.send(JSON.stringify({ type: 'hello', protocolVersion: 2, source: 'parts.mjs', aircraft: 'Cessna 172 (made up)' }));
t = 100;
const flyOn = async (seconds) => {
  for (let i = 0; i < seconds * 10; i++) {
    t += 0.1;
    second.send(JSON.stringify({ type: 'sample', sample: { ...first, simTimeS: t, airspeedKt: 100, verticalSpeedFpm: 0, pitchDeg: 2, bankDeg: 0, slipDeg: 0, engineRpm: 2300, throttleRatio: 0.7, rudderPedalRatio: 0, onGround: false, paused: false, simRate: 1 } }));
  }
  await new Promise((r) => setTimeout(r, 400));
};
await flyOn(2);
{
  const context = await browser.createBrowserContext();
  const page = await context.newPage();
  await page.setViewport({ width: 1300, height: 900 });
  await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false, firstFlightGuideSeen: true } });
  await page.goto(BASE + '/exercises/controls');
  await page.waitForSelector('.recorder button.begin');
  await new Promise((r) => setTimeout(r, 1500));
  const clicked = await page.evaluate(() => {
    const button = [...document.querySelectorAll('.recorder button')].find((b) => b.textContent.trim() === 'Continue the recording');
    button?.click();
    return !!button;
  });
  await flyOn(4);
  await page.screenshot({ path: `${out}/8-continued-lesson.png`, fullPage: true });
  const live = (await (await fetch(BASE + '/api/live')).json()).attempt;
  console.log('continue clicked:', clicked, '| now recording:', live?.id !== id && !!live, '| part:', live?.partId, '| parts passed so far:', live?.parts.filter((x) => x.passed).map((x) => x.partId).join(','));
  await post(`/api/attempts/${live.id}/finish`);
  await context.close();
}
await shot('9-continued-debrief', `/attempts/${id}`);
const list = await (await fetch(`${BASE}/api/courses/positive-rate-ppl/exercises/controls/attempts`)).json();
console.log('recordings listed:', list.length, '| tries:', list[0].tries, '| parts passed:', list[0].partsPassed.join(','));
second.close();
await browser.close();
