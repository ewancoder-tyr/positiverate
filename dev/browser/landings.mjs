// Flies one landing-stage exercise or part (stage 5) on a temporary school through the real page: Reposition and begin,
// then dev/sim-pilot's Pilot reacts to each prompt and follows the school's own glidepath (read from the running recording).
// node landings.mjs <script> <outDir> <maxSeconds>, scripts in landings-scripts.mjs. BASE defaults to the temporary school on :4311.
// It checks plumbing and where prompts fire, not flying skill: the Pilot is rough near the ground. It aborts more than 150 m off the
// centerline below 600 ft, and pauses the sim at the end.
import puppeteer from 'puppeteer-core';
import { mkdirSync, appendFileSync, writeFileSync } from 'node:fs';
import { pretendStudent } from './student.mjs';
import { Pilot, clamp, norm } from '../sim-pilot/auto.mjs';
import { get, set, cmd } from '../sim-pilot/xp.mjs';

const [name, out, secs] = process.argv.slice(2);
mkdirSync(out, { recursive: true });
const LOG = `${out}/${name}.log`; writeFileSync(LOG, '');
const log = (...a) => { const l = a.join(' '); console.log(l); appendFileSync(LOG, l + '\n'); };
const W = (ms) => new Promise((r) => setTimeout(r, ms));
const B = process.env.BASE ?? 'http://localhost:4311';
const S = (await import('./landings-scripts.mjs')).default(B)[name];

const browser = await puppeteer.launch({ executablePath: '/usr/bin/chromium', headless: true, args: ['--mute-audio'] });
const page = await browser.newPage();
await page.setViewport({ width: 1400, height: 900 });
await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false } });
page.on('dialog', (d) => { log('DIALOG', d.message().split('\n')[0]); d.accept(); });
page.on('pageerror', (e) => log('PAGEERROR', e.message));
await page.goto(`${B}/exercises/${S.exercise}`, { waitUntil: 'domcontentloaded' });
await page.waitForSelector('.recorder'); await W(1500);
const click = (text) => page.evaluate((text) => { const b = [...document.querySelectorAll('button')].find((b) => b.textContent.trim().startsWith(text)); b?.click(); return b ? (b.disabled ? 'disabled' : 'ok') : 'missing'; }, text);
if (S.part) log('part', await page.evaluate((t) => { const e = [...document.querySelectorAll('button, li, a, div')].reverse().find((x) => x.textContent.trim().endsWith(t) && x.textContent.trim().length < t.length + 6); e?.click(); return !!e; }, S.part));
await W(800);
if ((await get('sim/time/paused'))) await cmd('sim/operation/pause_toggle', 0);
const lat0 = await get('sim/flightmodel/position/latitude'), lon0 = await get('sim/flightmodel/position/longitude');
log('Reposition', await click('Reposition and begin'));

const pilot = new Pilot(`${out}/${name}-pilot.log`);
const ctx = { pilot, log, get, set, rwy: null, live: {}, prompt: '', t: 0, phase: 'start', clamp, norm };
let cleared = false;
for (let i = 0; i < 150; i++) {
  await W(100);
  const su = (await (await fetch(B + '/api/live')).json()).setUp;
  if (!su) cleared = true;
  else if (cleared && su.ok) { log('SETUP', su.note); await W(300); break; }
}
ctx.rwy = await get('sim/flightmodel/position/psi');
await pilot.start();
log(`PLACED rwy hdg(true)=${ctx.rwy.toFixed(0)} agl=${pilot.aglFt().toFixed(0)} gs=${(pilot.S.gs * 1.944).toFixed(0)} gnd=${pilot.S.gnd}`);
await S.begin(ctx);
const t0 = Date.now(); let last = ''; let started = false; let doneAt = null;
try {
  while ((Date.now() - t0) / 1000 < Number(secs)) {
    await W(250);
    ctx.t = (Date.now() - t0) / 1000;
    if (Math.round(ctx.t * 4) % 4 === 0 || !started) ctx.live = await (await fetch(B + '/api/live')).json();
    const live = ctx.live;
    const p = live.prompts?.at(-1)?.text ?? '';
    if (!started && live.attempt) {
      started = true; log(`START apt=${live.airportIdent}/${live.runwayName} cl=${live.centerlineOffsetM?.toFixed(1)} agl=${pilot.aglFt().toFixed(0)} ias=${pilot.S.ias.toFixed(0)}`);
    }
    if (!started) { await S.tick?.(ctx); continue; }
    if (p !== last && started) { last = p; ctx.prompt = p; log(`t=${ctx.t.toFixed(0)} PROMPT "${p}" | agl=${pilot.aglFt().toFixed(0)} ias=${pilot.S.ias.toFixed(0)} vs=${pilot.S.vs.toFixed(0)} cl=${live.centerlineOffsetM?.toFixed(0)} gnd=${pilot.S.gnd} g=${pilot.S.g?.toFixed(2)}`); await S.onPrompt?.(ctx, p); }
    if (started) await S.tick?.(ctx);
    if (started && Math.round(ctx.t) % 5 === 0 && Math.round(ctx.t * 4) % 4 === 0) log(`  t=${ctx.t.toFixed(0)} agl=${pilot.aglFt().toFixed(0)} ias=${pilot.S.ias.toFixed(0)} vs=${pilot.S.vs.toFixed(0)} hdg=${pilot.S.psi.toFixed(0)} cl=${live.centerlineOffsetM?.toFixed(0)} step=${JSON.stringify(live.attempt?.grade?.tasks?.map((x) => x.current?.stepId))} done=${live.attempt?.done}`);
    // Every try is graded and the next begins automatically: the first has ended when the attempt names a last try.
    if (started && (live.attempt?.done || live.attempt?.last) && !doneAt) { doneAt = ctx.t; log(`ATTEMPT DONE ${JSON.stringify(live.attempt?.last ?? null)}`); await S.after?.(ctx); }
    if (doneAt && ctx.t - doneAt > (S.linger ?? 8)) break;
    if (started && S.stopWhen?.(ctx)) { log("STOP by script"); break; }
    if (!pilot.S.gnd && pilot.aglFt() < 600 && Math.abs(live.centerlineOffsetM ?? 0) > 150) { log('ABORT: more than 150 m off the centerline, low'); pilot.aim({ lat: 'hdg', hdg: pilot.S.psi, vert: 'ias', speed: 75, thrMode: 'fixed', thr: 1, flap: 0.33, lowOk: false, protect: true }); await W(8000); break; }
    if (pilot.S.gnd && started && S.airborne && ctx.t > 20) { log('ON GROUND unexpectedly'); }
  }
  await page.screenshot({ path: `${out}/${name}-end.png`, fullPage: true });
  log('End', await click('End and debrief'));
  await page.waitForFunction(() => location.pathname.startsWith('/attempts/'), { timeout: 15000 }).catch((e) => log('NO NAVIGATION', e.message));
  await W(3500);
  await page.screenshot({ path: `${out}/${name}-debrief.png`, fullPage: true });
  const id = page.url().split('/attempts/')[1];
  if (id) { const j = await (await fetch(`${B}/api/attempts/${id}`)).json(); writeFileSync(`${out}/${name}-attempt.json`, JSON.stringify(j, null, 1)); log('GRADE passed=', j.grade?.passed, JSON.stringify(j.grade?.tasks?.map((t) => ({ t: t.taskId, cur: t.current?.stepId, checks: t.checks?.map((c) => `${c.id}:${c.status}:${c.actual}`) })))); }
} finally {
  await S.finish?.(ctx);
  await pilot.stop();
  if (!(await get('sim/time/paused'))) await cmd('sim/operation/pause_toggle', 0);
  log('sim paused', await get('sim/time/paused'));
  log('override', await get('sim/operation/override/override_joystick'));
  await browser.close();
}
process.exit(0);
