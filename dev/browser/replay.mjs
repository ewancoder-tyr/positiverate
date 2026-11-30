// Shows the replay's aircraft model with its surfaces moved: flies a made-up straight line on a temporary school, with the flaps
// out, then the yoke right, the yoke back, and the right pedal, and screenshots the replay close up at each from behind and from the side,
// then through the Ailerons, Elevator, and Rudder cameras, and on a phone.
// Start the school first, on its own data folder and without the connector:
//   dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:4311 --Storage:DataDir=<tmp> --Connector:Enabled=false
// node replay.mjs <outDir>   (SURFACES=1 also ticks Control surface deflection, for the deflection arrows; FORCES=1 keeps the force arrows and gives the flight a cruise's forces; SURFACE_FORCES=1 turns them into forces; DEFLECTION=0.1 scales the yoke and pedal stretches, to see small deflections)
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
socket.send(JSON.stringify({ type: 'hello', protocolVersion: 2, source: 'replay.mjs', aircraft: 'Cessna 172 (made up)' }));

const SECONDS_EACH = 8;
const DEFLECTION = Number(process.env.DEFLECTION ?? 1);
/** What the controls do in each stretch of the flight, with X-Plane's signs. */
const STRETCHES = [
  { name: 'clean' },
  { name: 'flaps-full', flapRatio: 1, flapDeployedRatio: 1 },
  { name: 'yoke-right', aileronDeg: 15 * DEFLECTION },
  { name: 'yoke-back', elevatorDeg: -20 * DEFLECTION },
  { name: 'right-pedal', rudderDeg: -20 * DEFLECTION },
];

let t = first.simTimeS;
let east = 0;
async function fly(controls) {
  for (let i = 0; i < SECONDS_EACH * 10; i++) {
    t += 0.1;
    east += 5;
    socket.send(JSON.stringify({ type: 'sample', sample: {
      ...first, simTimeS: t, latitudeDeg: 40, longitudeDeg: -100 + east / (111320 * Math.cos((40 * Math.PI) / 180)),
      altitudeFtMsl: 4000, heightFtAgl: 3000, headingDegMag: 90, headingDegTrue: 90, groundSpeedKt: 97, airspeedKt: 97, verticalSpeedFpm: 0,
      ...(process.env.FORCES === '1' && { alphaDeg: 1.5, totalWeightKg: 926, liftN: 8940, dragN: 930, thrustN: 1090, sideForceN: -170 }),
      pitchDeg: 0, bankDeg: 0, throttleRatio: 0.7, engineRpm: 2300, onGround: false, paused: false, simRate: 1,
      flapRatio: 0, flapDeployedRatio: 0, aileronDeg: 0, elevatorDeg: 0, rudderDeg: 0, ...controls,
    } }));
  }
  await new Promise((r) => setTimeout(r, 300));
}

const post = (path, body) => fetch(BASE + path, { method: 'POST', headers: { 'content-type': 'application/json', origin: BASE }, body: JSON.stringify(body ?? {}) })
  .then(async (r) => (r.ok ? (r.status === 204 ? null : r.json()) : Promise.reject(new Error(`${path}: ${r.status} ${await r.text()}`))));

await fly({});
const attempt = await post('/api/courses/positive-rate-ppl/exercises/straight-level/attempts', {});
for (const { name, ...controls } of STRETCHES) await fly(controls);
await post(`/api/attempts/${attempt.id}/finish`);
socket.close();

const browser = await puppeteer.launch({ executablePath: '/usr/bin/chromium', headless: true, args: ['--no-sandbox', '--enable-unsafe-swiftshader'] });
const page = await browser.newPage();
const problems = [];
page.on('console', (m) => { if (m.type() === 'error') problems.push(m.text()); });
page.on('requestfailed', (r) => problems.push(`failed: ${r.url()}`));
page.on('response', (r) => { if (r.status() >= 400) problems.push(`${r.status()}: ${r.url()}`); });
await page.setViewport({ width: 1300, height: 1000 });
await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false } });
await page.goto(`${BASE}/attempts/${attempt.id}`);
await page.waitForSelector('.replay-canvas canvas');
await new Promise((r) => setTimeout(r, 2500));

const canvas = await page.$('.replay-canvas canvas');
await canvas.scrollIntoView();
const box = await canvas.boundingBox();
const middle = [box.x + box.width / 2, box.y + box.height / 2];
// Forces off (unless FORCES=1) and the map away, so only the aircraft is in the picture.
await page.evaluate((keep) => {
  const forces = [...document.querySelectorAll('.replay-controls label')].find((l) => l.textContent.includes('Forces')).querySelector('input');
  if (forces.checked !== keep) forces.click();
}, process.env.FORCES === '1');
await page.evaluate((wanted) => {
  const surfaces = [...document.querySelectorAll('.replay-controls label')].find((l) => l.textContent.includes('Control surface deflection')).querySelector('input');
  if (surfaces.checked !== wanted) surfaces.click();
}, process.env.SURFACES === '1');
await page.evaluate((wanted) => {
  const asForce = [...document.querySelectorAll('.replay-controls label')].find((l) => l.textContent.includes('As the force')).querySelector('input');
  if (!asForce.disabled && asForce.checked !== wanted) asForce.click();
}, process.env.SURFACE_FORCES === '1');
await page.mouse.move(...middle);
for (let i = 0; i < 9; i++) await page.mouse.wheel({ deltaY: -100 });

/** Swings the chase camera by dragging. */
async function drag(dx, dy) {
  await page.mouse.move(...middle);
  await page.mouse.down();
  await page.mouse.move(middle[0] + dx, middle[1] + dy, { steps: 8 });
  await page.mouse.up();
}

for (const [index, { name }] of STRETCHES.entries()) {
  await page.evaluate((share) => {
    const slider = document.querySelector('.timeline input[type=range]');
    slider.value = String(+slider.min + (+slider.max - +slider.min) * share);
    slider.dispatchEvent(new Event('input', { bubbles: true }));
  }, (index + 0.6) / STRETCHES.length);
  await new Promise((r) => setTimeout(r, 400));
  await canvas.screenshot({ path: `${out}/${index + 1}-${name}-behind.png` });
  await drag(190, -25);
  await new Promise((r) => setTimeout(r, 300));
  await canvas.screenshot({ path: `${out}/${index + 1}-${name}-side.png` });
  await drag(-190, 25);
}
await drag(-330, -10);
await new Promise((r) => setTimeout(r, 300));
await canvas.screenshot({ path: `${out}/6-front.png` });

// The close-up cameras, each at the stretch that moves its surface, then on a phone.
const seek = (share) => page.evaluate((to) => {
  const slider = document.querySelector('.timeline input[type=range]');
  slider.value = String(+slider.min + (+slider.max - +slider.min) * to);
  slider.dispatchEvent(new Event('input', { bubbles: true }));
}, share);
const view = (label) => page.evaluate((text) => [...document.querySelectorAll('.replay .seg button')].find((b) => b.textContent.trim() === text).click(), label);
for (const [label, stretch] of [['Ailerons', 0], ['Ailerons', 1], ['Ailerons', 2], ['Elevator', 0], ['Elevator', 3], ['Rudder', 0], ['Rudder', 4]]) {
  await view(label);
  await seek((stretch + 0.6) / STRETCHES.length);
  await new Promise((r) => setTimeout(r, 400));
  await canvas.screenshot({ path: `${out}/7-${label.toLowerCase()}-${STRETCHES[stretch].name}.png` });
}
await page.setViewport({ width: 390, height: 800 });
await new Promise((r) => setTimeout(r, 600));
await (await page.$('section.replay')).screenshot({ path: `${out}/8-phone.png` });
if (await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth)) problems.push('phone: scrolls sideways');

console.log(problems.length ? problems.join('\n') : 'No console errors.');
await browser.close();
