// Flies one part of a lesson of C172 PPL: Extreme conditions in the real sim, on a temporary school, through the real page's buttons:
// the part picker, Set the weather, the failure agreement, Reposition and begin (or Reposition and continue), End and debrief.
//   BASE=http://localhost:<port> node extreme.mjs <script> <outDir> <maxSeconds> [key=value ...]
// Scripts: sf-takeoff, sf-landing, ef-ahead, ef-back, xw-moderate, xw-maximum, xw-rough. Options: mode=begin|continue|level (which button starts it),
// weather=1 (press Set the weather first), and each script's own (speeds, aiming point, a late reaction) for a flight that should fail.
// dev/sim-pilot's Pilot flies; it is a test program, not a safe pilot. It refuses the school on the default port.
import puppeteer from 'puppeteer-core';
import { mkdirSync, appendFileSync, writeFileSync } from 'node:fs';
import { schoolToChange } from './school.mjs';
import { Pilot, clamp, norm } from '../sim-pilot/auto.mjs';
import { get, set, cmd } from '../sim-pilot/xp.mjs';

const COURSE = 'positive-rate-ppl-extreme';
const [name, out, secs, ...rest] = process.argv.slice(2);
const opt = Object.fromEntries(rest.map((a) => a.split('=')));
const num = (k, d) => (opt[k] === undefined ? d : Number(opt[k]));
const B = schoolToChange('extreme.mjs');
if (/:4300(\/|$)/.test(B)) throw new Error('extreme.mjs flies on a temporary school only.');
mkdirSync(out, { recursive: true });
const tag = opt.tag ?? name;
const LOG = `${out}/${tag}.log`; writeFileSync(LOG, '');
const log = (...a) => { const l = a.join(' '); console.log(l); appendFileSync(LOG, l + '\n'); };
const W = (ms) => new Promise((r) => setTimeout(r, ms));
const json = async (path) => (await fetch(B + path)).json();
const FT = 3.28084, KT = 1.94384;
const GLIDE = (gsKt, tan) => -gsKt * 101.27 * tan;

/** The path down to an aiming point: a straight line from where the aircraft was placed. Vertical speed to hold it. */
function pathVs(c, aim) {
  const P = c.pilot, along = P.S.along + c.along0, h = P.aglFt();
  c.tan ??= (c.h0 / FT) / (aim - c.along0);
  const want = Math.max(0, (aim - along) * c.tan * FT), base = GLIDE(P.S.gs * KT, c.tan);
  return Math.round(clamp(base + 5 * (want - h), base - 400, base + 350));
}
// Toe brakes written by a program are put back to the pedals' own (none) each frame unless they are overridden.
const brakes = async (v) => { await set('sim/operation/override/override_toe_brakes', v > 0 ? 1 : 0); await set('sim/cockpit2/controls/left_brake_ratio', v); await set('sim/cockpit2/controls/right_brake_ratio', v); };
/**
 * The school's own runway geometry, read from the running recording once a second: the Pilot's line was taken from where the aircraft was placed,
 * a moment late and with the heading read there, so its distance along and across the runway are corrected to the school's.
 */
async function calibrate(c) {
  if (!c.live.attempt?.id || (c.calT && c.t - c.calT < 1)) return;
  c.calT = c.t;
  try {
    const last = async (f) => (await json(`/api/attempts/${c.live.attempt.id}/series?field=${f}`)).at(-1);
    const [a, x] = [await last('runwayAlongM'), await last('centerlineOffsetM')];
    const P = c.pilot;
    // Never a correction from a reading that isn't there yet: one NaN here would leave the Pilot without a line for the rest of the flight.
    const [da, dx] = [a?.v - (P.S.along + c.along0), x?.v - P.S.xt];
    if (Number.isFinite(da)) c.along0 += 0.5 * da;
    if (Number.isFinite(dx)) P.aim({ xtBias: (P.T.xtBias ?? 0) + 0.5 * dx });
  } catch { /* keep the last */ }
}
const noseDown = async () => (await get('sim/flightmodel2/gear/on_ground'))[0] === 1;
const along = (c) => c.pilot.S.along + c.along0;

/**
 * The flare and the touchdown shared by the landings. Below the flare height the sink is led down with the height by the pitch attitude directly
 * (the Pilot's own vertical-speed hold is too slow for three seconds of flare), the power comes off over a few seconds, then the nosewheel and the brakes.
 */
async function land(c, { flareFt = 14, idleFt = 14, sink = [14, 120], brake = 0.8, flapsUp = false, yokeBack = false, roll = 0, until = 2, idleOver = 2 }) {
  const P = c.pilot, S = P.S, agl = P.aglFt();
  if (c.phase === 'final' && agl < Math.max(flareFt, idleFt)) {
    if (agl < idleFt && !c.idleT) { c.idleT = c.t; c.thr0 = P.thrOut; P.aim({ thrMode: 'fixed', thr: P.thrOut }); c.log(`IDLE from ${agl.toFixed(0)} ft, along ${along(c).toFixed(0)} m, ias ${S.ias.toFixed(0)}, throttle ${c.thr0.toFixed(2)}`); }
    if (agl < flareFt) { c.phase = 'flare'; c.th0 = S.th; c.flareT = c.t; c.log(`FLARE at ${agl.toFixed(0)} ft, along ${along(c).toFixed(0)} m, ias ${S.ias.toFixed(0)}, vs ${S.vs.toFixed(0)}, pitch ${S.th.toFixed(1)}`); }
  }
  if (c.idleT && c.phase !== 'roll') P.aim({ thrMode: 'fixed', thr: Math.max(0, c.thr0 * (1 - (c.t - c.idleT) / idleOver)) });
  if (c.phase === 'flare') {
    const want = -(agl * sink[0] + sink[1]);
    P.aim({ vert: 'pitch', pitchGain: 3, theta: clamp(c.th0 + 1.2 * (c.t - c.flareT) + 0.04 * (want - S.vs), -4, 11) });
    if (S.gnd) { c.phase = 'mains'; c.tdT = c.t; c.log(`TOUCHDOWN ias ${S.ias.toFixed(0)} along ${along(c).toFixed(0)} m xt ${S.xt?.toFixed(1)} m vs ${S.vs.toFixed(0)} g ${S.g?.toFixed(2)} hdgOff ${norm(S.psi - c.rwy).toFixed(1)} bank ${S.ph.toFixed(1)} pitch ${S.th.toFixed(1)}`); P.aim({ vert: 'pitch', pitchGain: 1, theta: Math.max(S.th, 4), groundRoll: roll * 0.5 }); }
  } else if (c.phase === 'mains') {
    if (c.t - c.tdT > 1) P.aim({ theta: -3 });
    if (!c.noseT && await noseDown()) { c.noseT = c.t; c.log(`NOSEWHEEL down at ${S.ias.toFixed(0)} kts, along ${along(c).toFixed(0)} m`); }
    // The brakes a second after the nosewheel: the step that grades "no brakes before it" ends a moment after the wheel is down.
    if (c.noseT && c.t - c.noseT > 1) c.phase = 'roll';
  } else if (c.phase === 'roll') {
    P.aim({ theta: yokeBack ? 12 : -3, flap: flapsUp ? 0 : P.T.flap, groundRoll: roll });
    await brakes(S.gs * KT > until ? brake : 1);
    if (S.gs * KT < 1 && !c.stopped) { c.stopped = true; c.log(`STOPPED at along ${along(c).toFixed(0)} m, xt ${S.xt?.toFixed(1)} m`); }
  }
}

/** A takeoff roll steered along the centerline, the rotation, and the climb along the extended centerline. */
function roll(c, rotateAt, theta = 9) {
  const P = c.pilot, S = P.S;
  if (S.gnd) { if (S.ias >= rotateAt && P.T.theta !== theta) { P.aim({ theta }); c.log(`ROTATE at ${S.ias.toFixed(0)} kts, along ${along(c).toFixed(0)} m`); } return true; }
  if (!c.off) { c.off = true; c.log(`LIFT-OFF at ${S.ias.toFixed(0)} kts, along ${along(c).toFixed(0)} m`); }
  return false;
}

const onRunway = { ground: true, steer: true, lat: 'line', rud: 'coord', vert: 'pitch', theta: 0, thrMode: 'fixed', thr: 0, protect: false, lowOk: true, pedal: 0.06 };
const awayLevel = (c) => c.pilot.aim({ lat: 'hdg', hdg: c.pilot.S.psi, vert: 'alt', alt: c.pilot.alt(), thrMode: 'auto', speed: 90, flap: 0, lowOk: false, protect: true, rud: 'coord' });

function crosswind(part) {
  return {
    exercise: 'crosswind-landing', index: ['moderate', 'maximum', 'rough'].indexOf(part), along0: -3 * 1852,
    async begin(c) { c.speed = num('speed', 70); c.side = num('side', -1); c.pilot.aim({ ...onRunway, vert: 'vs', vs: -350, thrMode: 'auto', speed: c.speed, flap: 0.67 }); c.phase = 'final'; },
    onPrompt(c, p) {
      if (p.startsWith('Short final') && num('decrab', 1)) { c.log(`SIDESLIP from along ${along(c).toFixed(0)} m`); c.pilot.aim({ lat: 'slip', rud: 'align', alignHdg: c.rwy, speed: num('short', 67) }); c.pilot.lineI = 0; }
    },
    async tick(c) {
      if (c.phase === 'final') c.pilot.aim({ vs: pathVs(c, num('aim', 150)) });
      await land(c, { flareFt: num('flare', 18), idleFt: num('idle', 22), sink: [12, 80], brake: 0.45, roll: c.side * num('aileron', 0.7), until: 3, idleOver: 3 });
    },
  };
}

function engineFailure(part) {
  const back = part === 'turn-back';
  return {
    exercise: 'engine-failure', index: back ? 1 : 0, along0: 30, agree: true,
    async begin(c) { c.pilot.aim({ ...onRunway, flap: 0 }); c.phase = 'ground'; },
    async onPrompt(c, p) {
      const P = c.pilot;
      if (p.startsWith('Full power')) { await set('sim/cockpit2/controls/parking_brake_ratio', 0); P.aim({ thr: 1 }); }
      if (p.startsWith('Engine failure')) { c.failedAt = c.t; c.hdg0 = P.S.psi; c.log(`FAILURE heard at ${P.aglFt().toFixed(0)} ft agl, ias ${P.S.ias.toFixed(0)}, rpm ${P.S.rpm?.toFixed(0)}, along ${along(c).toFixed(0)} m`); }
      if (p.startsWith('Turn left')) { c.turning = true; P.aim({ lat: 'bank', bank: -num('bank', 43), rollRate: 15, speed: num('turnSpeed', 70) }); }
    },
    async tick(c) {
      const P = c.pilot, S = P.S, agl = P.aglFt();
      if (c.phase === 'ground') { if (!roll(c, 55, 8)) { c.phase = 'climb'; P.aim({ vert: 'ias', speed: 75 }); } }
      if (c.phase === 'climb' && c.failedAt && c.t - c.failedAt >= num('react', 1)) { c.phase = 'glide'; c.log(`NOSE DOWN at ${agl.toFixed(0)} ft, ias ${S.ias.toFixed(0)}`); P.aim({ vert: 'ias', speed: num('glide', 68), lat: 'hdg', hdg: c.hdg0 }); }
      if (c.phase === 'glide' && c.turning && Math.abs(norm(S.psi - (c.hdg0 + 180))) < 22) { c.turning = false; c.rolledOut = true; c.log(`ROLL OUT at ${agl.toFixed(0)} ft, heading ${S.psi.toFixed(0)}`); P.aim({ lat: 'hdg', hdg: (c.hdg0 + 180) % 360, rollRate: 15, speed: num('glide', 68) }); }
      if (c.phase === 'glide' && !c.turning && agl < 30) { c.phase = 'final'; }
      if (c.phase === 'final' || c.phase === 'flare' || c.phase === 'mains' || c.phase === 'roll') {
        if (c.phase === 'final') P.aim({ steer: false, pedal: 0 });
        await land(c, { flareFt: 30, idleFt: 30, sink: [12, 70], brake: 0.6, until: 1 });
      }
    },
  };
}

const SCRIPTS = {
  'sf-takeoff': {
    exercise: 'short-field', index: 0, along0: 30,
    async begin(c) { await set('sim/cockpit2/controls/parking_brake_ratio', 1); c.pilot.aim({ ...onRunway, flap: 0.33 }); },
    async onPrompt(c, p) {
      const P = c.pilot;
      if (p.startsWith('Hold the brakes')) P.aim({ thr: 1 });
      if (p.startsWith('Release the brakes')) { await set('sim/cockpit2/controls/parking_brake_ratio', 0); c.log(`BRAKES OFF rpm ${P.S.rpm?.toFixed(0)}`); }
      if (p.startsWith('Obstacle cleared')) P.aim({ vert: 'ias', speed: 68 });
      if (p.startsWith('Flaps up')) P.aim({ flap: 0, speed: 75 });
    },
    async tick(c) {
      const P = c.pilot, S = P.S;
      if (roll(c, num('rotate', 46), num('pitch', 9))) return;
      // To the obstacle the airspeed is held with the pitch attitude directly: the Pilot's own airspeed hold is too slow for six seconds of climb.
      if (!c.at50) P.aim({ vert: 'pitch', theta: clamp(num('pitch', 9) + 1.5 + 0.9 * (S.ias - num('obstacle', 56)), 5, 16) });
      if (!c.at50 && P.aglFt() >= 50) { c.at50 = true; c.log(`50 FT at ${S.ias.toFixed(0)} kts, along ${along(c).toFixed(0)} m`); P.aim({ vert: 'ias', speed: 66 }); }
    },
    after: awayLevel,
  },
  'sf-landing': {
    exercise: 'short-field', index: 1, along0: -2 * 1852,
    async begin(c) { c.pilot.aim({ ...onRunway, vert: 'vs', vs: -330, thrMode: 'auto', speed: num('speed', 61), flap: 1 }); c.phase = 'final'; },
    // The power comes off when the instructor calls for it, 200 m before the threshold, unless a height is given for it.
    onPrompt(c, p) { if (p.startsWith('Threshold') && opt.idle === undefined) c.idleNow = true; },
    async tick(c) {
      if (c.phase === 'final') c.pilot.aim({ vs: pathVs(c, num('aim', 50)) });
      await land(c, { flareFt: num('flare', 16), idleFt: c.idleNow ? 1000 : num('idle', 0), sink: [13, 70], brake: num('brake', 0.85), flapsUp: true, yokeBack: true, idleOver: 3 });
    },
  },
  'ef-ahead': engineFailure('land-ahead'),
  'ef-back': engineFailure('turn-back'),
  'xw-moderate': crosswind('moderate'),
  'xw-maximum': crosswind('maximum'),
  'xw-rough': crosswind('rough'),
};
const S = SCRIPTS[name];
if (!S) throw new Error(`No script ${name}. One of: ${Object.keys(SCRIPTS).join(', ')}`);

// A recording left running by a run that broke is thrown away: the page would show it in place of the start screen.
const stray = (await json('/api/live')).attempt?.id;
if (stray) { await fetch(`${B}/api/attempts/${stray}/discard`, { method: 'POST', headers: { Origin: B } }); log('DISCARDED a recording left running', stray); }
// The temporary school's own student takes this course, with nothing locked.
const student = await json('/api/student');
await fetch(`${B}/api/student/preferences`, { method: 'PUT', headers: { 'Content-Type': 'application/json', Origin: B }, body: JSON.stringify({ ...student.preferences, activeCourse: COURSE, welcomed: true, lockLessons: false, cues: true }) });

const browser = await puppeteer.launch({ executablePath: '/usr/bin/chromium', headless: true, args: ['--mute-audio'] });
const page = await browser.newPage();
await page.setViewport({ width: 1400, height: 1000 });
page.on('dialog', (d) => { log('DIALOG', d.message().replace(/\n+/g, ' / ').slice(0, 260)); d.accept(); });
page.on('pageerror', (e) => log('PAGEERROR', e.message));
page.on('console', (m) => { if (m.type() === 'error' && !m.text().includes('speech')) log('CONSOLE', m.text().slice(0, 200)); });
await page.goto(`${B}/exercises/${S.exercise}`, { waitUntil: 'domcontentloaded' });
await page.waitForSelector('.recorder'); await W(1500);
const click = (text) => page.evaluate((text) => { const b = [...document.querySelectorAll('button')].find((b) => b.textContent.trim().startsWith(text)); if (!b) return 'missing'; if (b.disabled) return 'disabled'; b.click(); return 'ok'; }, text);
const picked = await page.evaluate((index) => {
  const b = [...document.querySelectorAll('.part-choice button')][index];
  b?.click();
  return b?.querySelector('.t')?.textContent.trim() ?? 'missing';
}, S.index);
log('PART', picked);
await W(600);
if (await get('sim/time/paused')) await cmd('sim/operation/pause_toggle', 0);

if (opt.weather) {
  const before = (await json('/api/live')).weather;
  log('Set the weather', await click('Set the weather'));
  for (let i = 0; i < 150; i++) { await W(200); const w = (await json('/api/live')).weather; if (w && JSON.stringify(w) !== JSON.stringify(before)) { log('WEATHER', JSON.stringify(w)); break; } }
  await W(1500);
  const sp = await get('sim/weather/region/wind_speed_msc'), dir = await get('sim/weather/region/wind_direction_degt'), tb = await get('sim/weather/region/turbulence');
  log(`SIM WIND layer0 ${(sp[0] * KT).toFixed(1)} kts from ${dir[0].toFixed(0)}° true, turbulence ${tb[0].toFixed(2)} of 10; at the aircraft x ${(await get('sim/weather/aircraft/wind_now_x_msc')).toFixed(2)} z ${(await get('sim/weather/aircraft/wind_now_z_msc')).toFixed(2)} m/s`);
}
if (S.agree) log('AGREE', await page.evaluate(() => { const i = document.querySelector('.agree input'); if (!i) return 'no tick box'; if (!i.checked) i.click(); return 'ticked'; }));
await W(300);
await page.screenshot({ path: `${out}/${tag}-0-start.png`, fullPage: true });
const button = opt.mode === 'continue' ? 'Reposition and continue' : 'Reposition and begin';
const before = (await json('/api/live')).setUp;
// A student's throttle is where their hand left it. Set up never moves it, and after a flight at full power nobody would be steering.
await set('sim/cockpit2/engine/actuators/throttle_ratio_all', S.along0 > 0 ? 0 : 0.3);
log(button, await click(button));

const pilot = new Pilot(`${out}/${tag}-pilot.log`);
pilot.thrOut = 0;
const ctx = { pilot, log, rwy: null, live: {}, t: 0, phase: 'start', along0: S.along0 };
// The page places the aircraft and then begins the recording (or its next sitting): the Pilot takes over the moment that one is there.
let seen = Math.max(0, ...(((await json('/api/live')).prompts ?? []).map((p) => p.number)));
for (let i = 0; i < 300; i++) {
  await W(100);
  const l = await json('/api/live');
  if (l.attempt) { log('SETUP', l.setUp?.ok, l.setUp?.note); break; }
  if (l.setUp && l.setUp.ok === false && JSON.stringify(l.setUp) !== JSON.stringify(before)) { log('SETUP FAILED', l.setUp.note); break; }
}
const flapAt = async () => `${(await get('sim/cockpit2/controls/flap_ratio')).toFixed(2)}/${(await get('sim/flightmodel2/controls/flap_handle_deploy_ratio')).toFixed(2)}`;
ctx.rwy = await get('sim/flightmodel/position/psi');
log('FLAPS after the set-up, lever/deployed:', await flapAt());
await pilot.start();
while (pilot.S.lat === undefined || pilot.S.lon === undefined || pilot.S.vx === undefined || pilot.S.vz === undefined) await W(50);
ctx.h0 = pilot.aglFt();
pilot.aim({ line: { lat: pilot.S.lat, lon: pilot.S.lon, hdg: ctx.rwy } });
const rpm0 = (await get('sim/cockpit2/engine/indicators/engine_speed_rpm'))[0];
log(`PLACED rwy hdg(true)=${ctx.rwy.toFixed(1)} agl=${ctx.h0.toFixed(0)} ft gs=${(pilot.S.gs * KT).toFixed(0)} gnd=${pilot.S.gnd} rpm=${rpm0.toFixed(0)} flap=${(await get('sim/cockpit2/controls/flap_ratio')).toFixed(2)}`);
let abort = rpm0 < 450 ? 'engine not running' : null;
if (!abort) await S.begin(ctx);
const t0 = Date.now(); let started = false; let doneAt = null; let lastTry = null; let attemptId = null; let nextLive = 0;
try {
  while (!abort && (Date.now() - t0) / 1000 < Number(secs)) {
    await W(100);
    ctx.t = (Date.now() - t0) / 1000;
    if (ctx.t >= nextLive) { nextLive = ctx.t + 0.4; ctx.live = await json('/api/live'); }
    const live = ctx.live, P = pilot;
    if (!started && live.attempt) { started = true; attemptId = live.attempt.id; lastTry = JSON.stringify(live.attempt.last ?? null); log(`START attempt ${attemptId} apt=${live.airportIdent}/${live.runwayName} cl=${live.centerlineOffsetM?.toFixed(1)} level=${live.attempt.level} part=${live.attempt.partId}`); }
    for (const p of live.prompts ?? []) {
      if (p.number <= seen) continue;
      seen = p.number;
      log(`t=${ctx.t.toFixed(0)} SAID "${p.text}" | along=${along(ctx).toFixed(0)} agl=${P.aglFt().toFixed(0)} ias=${P.S.ias.toFixed(0)} vs=${P.S.vs.toFixed(0)} xt=${P.S.xt?.toFixed(1)} gnd=${P.S.gnd}`);
      if (started) await S.onPrompt?.(ctx, p.text);
    }
    if (started && S.along0 < 0) await calibrate(ctx);
    if (started) await S.tick?.(ctx);
    if (started && Math.round(ctx.t * 10) % 50 === 0) log(`  t=${ctx.t.toFixed(0)} ${ctx.phase} along=${along(ctx).toFixed(0)} agl=${P.aglFt().toFixed(0)} ias=${P.S.ias.toFixed(0)} vs=${P.S.vs.toFixed(0)} hdg=${P.S.psi.toFixed(0)} ph=${P.S.ph.toFixed(0)} xt=${P.S.xt?.toFixed(1)} step=${JSON.stringify(live.attempt?.grade?.tasks?.map((x) => x.current?.stepId).filter(Boolean))}`);
    const tryNow = JSON.stringify(live.attempt?.last ?? null);
    if (started && !doneAt && (live.attempt?.done || tryNow !== lastTry)) { doneAt = ctx.t; log(`TRY DONE done=${live.attempt?.done} last=${tryNow} now part=${live.attempt?.partId} level=${live.attempt?.level}`); await S.after?.(ctx); }
    if (doneAt && ctx.t - doneAt > num('linger', 6)) break;
    if (started && ctx.t > 6 && !doneAt && !P.S.gnd && S.along0 < 0 && !(Number.isFinite(P.S.xt) && Number.isFinite(along(ctx)))) { abort = 'the Pilot has no line to fly along'; awayLevel(ctx); P.aim({ lat: 'bank', bank: 0, vert: 'ias', speed: 75, thrMode: 'fixed', thr: 1 }); await W(15000); }
    if (started && !doneAt && !P.S.gnd && P.aglFt() < 500 && Math.abs(P.S.xt ?? 0) > 200 && !S.agree) { abort = 'more than 200 m off the centerline, low'; awayLevel(ctx); P.aim({ vert: 'ias', speed: 75, thrMode: 'fixed', thr: 1 }); await W(10000); }
  }
  if (abort) log('ABORT:', abort);
  await page.screenshot({ path: `${out}/${tag}-1-end.png`, fullPage: true });
  if (attemptId) {
    log('End', await click('End and debrief'));
    await page.waitForFunction(() => location.pathname.startsWith('/attempts/'), { timeout: 15000 }).catch((e) => log('NO NAVIGATION', e.message));
    await W(3000);
    await page.screenshot({ path: `${out}/${tag}-2-debrief.png`, fullPage: true });
    const j = await json(`/api/attempts/${attemptId}`);
    writeFileSync(`${out}/${tag}-attempt.json`, JSON.stringify(j, null, 1));
    const tries = j.grade?.tries ?? [];
    log(`RECORDING passed=${j.grade?.passed} level=${j.grade?.level} parts=${JSON.stringify(j.grade?.parts)}`);
    for (const t of tries) {
      log(` TRY ${t.number} part=${t.partId} level=${t.grade.level} passed=${t.grade.passed} score=${t.grade.score}`);
      for (const task of t.grade.tasks) for (const ch of task.checks) if (ch.status !== 'pass' || /Ground roll|Distance|Stopped|wind|Height|height|cost/.test(ch.label)) log(`   ${ch.status.toUpperCase()} ${ch.id}: ${ch.label} | ${ch.expected} | ${ch.actual}`);
    }
  }
} finally {
  await brakes(0).catch(() => undefined);
  await set('sim/operation/override/override_toe_brakes', 0).catch(() => undefined);
  if (pilot.S.gnd) { await set('sim/cockpit2/controls/parking_brake_ratio', 1); await set('sim/cockpit2/engine/actuators/throttle_ratio_all', 0); }
  // In the air the Pilot flies level until the sim is paused; then its last deflections are taken off the controls.
  if (!(await get('sim/time/paused'))) await cmd('sim/operation/pause_toggle', 0);
  await pilot.stop();
  for (const n of ['yoke_pitch_ratio', 'yoke_roll_ratio', 'yoke_heading_ratio']) await set('sim/joystick/' + n, 0).catch(() => undefined);
  log(`LEFT paused=${await get('sim/time/paused')} override=${await get('sim/operation/override/override_joystick')} gnd=${pilot.S.gnd} agl=${pilot.aglFt().toFixed(0)} ft rpm=${(await get('sim/cockpit2/engine/indicators/engine_speed_rpm'))[0].toFixed(0)} engfail=${await get('sim/operation/failures/rel_engfai0')}`);
  await browser.close();
}
process.exit(0);
