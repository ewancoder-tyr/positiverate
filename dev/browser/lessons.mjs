// Flies exercises one after another through the real page, with dev/sim-pilot/auto.mjs at the controls.
//   BASE=<school> node lessons.mjs <outDir> <exerciseId>[:part,part] [<exerciseId> ...]
// It records flights in that school, so it takes no school by default (school.mjs).
// The exercises are those of C172 PPL: First Solo; for another course name it: COURSE=positive-rate-ppl-extreme node lessons.mjs ...
// An exercise flown in parts is flown part by part, going to the next over the API after each. Naming parts after a colon flies only those, in that order.
// For each: Reposition and begin (or Begin exercise), follow the live step targets, press Skip step when a step can't be flown,
// End and debrief, screenshot the debrief, and append one line to <outDir>/results.jsonl.
// It teleports the aircraft and takes the controls. Between exercises and at the end it holds level flight: touch <outDir>/stop to end and release.
import puppeteer from 'puppeteer-core';
import { pretendStudent } from './student.mjs';
import { schoolToChange } from './school.mjs';
import { appendFileSync, existsSync, mkdirSync, rmSync } from 'node:fs';
import { Pilot, norm } from '../sim-pilot/auto.mjs';
import { get, set, cmd } from '../sim-pilot/xp.mjs';

const [out, ...ids] = process.argv.slice(2);
const B = schoolToChange('lessons.mjs');
const W = (ms) => new Promise((r) => setTimeout(r, ms));
mkdirSync(out, { recursive: true });
rmSync(`${out}/stop`, { force: true });
const say = (...a) => { const line = a.join(' '); console.log(line); appendFileSync(`${out}/run.log`, line + '\n'); };
const api = async (path) => (await fetch(B + '/api' + path)).json();

const COURSE = process.env.COURSE ?? 'positive-rate-ppl';
const syllabus = await api(`/courses/${COURSE}/syllabus`);
const specs = Object.fromEntries(syllabus.exercises.map((e) => [e.exerciseId, e]));

const pilot = new Pilot(`${out}/pilot.log`);
await pilot.start();
if (await get('sim/time/paused')) await cmd('sim/operation/pause_toggle', 0);

const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true, args: ['--hide-scrollbars', '--mute-audio', '--autoplay-policy=no-user-gesture-required'] });
const page = await browser.newPage();
await page.setViewport({ width: 1400, height: 900 });
await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false }, course: COURSE });
let problems = [], speech = 0;
page.on('dialog', (d) => d.accept());
page.on('console', (m) => { if (m.type() === 'error') problems.push('console: ' + m.text()); });
page.on('pageerror', (e) => problems.push('pageerror: ' + e.message));
page.on('response', (r) => { if (r.url().includes('/api/speech')) { speech++; if (r.status() >= 400) problems.push(`speech ${r.status()}`); } else if (r.status() >= 400) problems.push(`http ${r.status()} ${r.url().replace(B, '')}`); });
const click = (text) => page.evaluate((text) => { const b = [...document.querySelectorAll('button')].find((b) => b.textContent.trim() === text); if (b && !b.disabled) { b.click(); return true; } return false; }, text);

/** What the pilot goes back to between exercises. */
const cruise = () => pilot.aim({ lat: 'hdg', hdg: pilot.S.psi, vert: 'alt', alt: pilot.alt(), thrMode: 'auto', speed: 100, rud: 'coord', flap: 0, protect: true, rollRate: 8 });

/** Per-step corrections where the conditions alone don't say how to fly it. */
const OVERRIDES = {
  'adv-emergency-descent': { desc: { vert: 'ias', speed: 118 } },
  // Effects of the controls. The elevator part is flown at fixed power, by attitude: the airspeed must follow the nose, not the throttle.
  // The aileron part is flown with the rudder left alone and brisk rolls, so the nose can swing.
  controls: (task, step) => ({
    push: {
      nose: { vert: 'pitch', theta: pilot.S.th - 5.5, thrMode: 'fixed', thr: pilot.thrOut, lat: 'bank', bank: 0 },
      speed: { vert: 'pitch', theta: pilot.T.theta, thrMode: 'fixed' },
      level: { vert: 'alt', alt: pilot.alt(), thrMode: 'fixed' },
      back: { vert: 'alt', alt: pilot.T.alt, thrMode: 'fixed' },
    },
    pull: {
      nose: { vert: 'pitch', theta: pilot.S.th + 5.5, thrMode: 'fixed', thr: pilot.thrOut, lat: 'bank', bank: 0 },
      speed: { vert: 'pitch', theta: pilot.T.theta, thrMode: 'fixed' },
      level: { vert: 'alt', alt: pilot.alt(), thrMode: 'fixed' },
      back: { vert: 'alt', alt: pilot.T.alt, thrMode: 'fixed' },
    },
    adverse: {
      roll1: { lat: 'bank', bank: 22, rollRate: 30, rud: 'fixed', pedal: 0 },
      roll2: { lat: 'bank', bank: -22, rollRate: 30, rud: 'fixed', pedal: 0 },
      roll3: { lat: 'bank', bank: 22, rollRate: 30, rud: 'fixed', pedal: 0 },
      roll4: { lat: 'bank', bank: -22, rollRate: 30, rud: 'fixed', pedal: 0 },
      yaw: { lat: 'bank', bank: 0, rollRate: 10, rud: 'fixed', pedal: 0 },
      wings: { lat: 'bank', bank: 0, rollRate: 8, rud: 'coord' },
    },
    together: { landmark: { rud: 'coord', rollRate: 10 } },
  })[task]?.[step],
};

/** Turns a step's conditions into targets for the pilot. Targets it doesn't mention carry over from the step before. */
function plan(exId, step, ctx) {
  const S = pilot.S, P = pilot.T, T = {};
  const cs = step.conditions ?? [];
  const has = (f, op) => cs.find((c) => c.field === f && (!op || c.op === op));
  const il = step.text.search(/\bleft\b/i), ir = step.text.search(/\bright\b/i);
  const dir = il >= 0 && (ir < 0 || il < ir) ? -1 : ir >= 0 ? 1 : Math.abs(S.ph) > 8 ? Math.sign(S.ph) : -1;
  const thrMode = () => T.thrMode ?? P.thrMode, thr = () => T.thr ?? P.thr;
  T.protect = true;

  if (has('airspeedKt', 'near') && has('airspeedKt', 'steady') && has('pitchDeg', 'steady') && has('bankDeg', 'abs<=') && has('verticalSpeedFpm', 'abs<=')) {
    return { lat: 'hdg', hdg: S.psi, vert: 'alt', alt: pilot.alt(), thrMode: 'auto', speed: has('airspeedKt', 'near').value, rud: 'coord', protect: true };
  }

  for (const c of cs) {
    if (c.field === 'throttleRatio') {
      T.thrMode = 'fixed';
      if (c.op === '<=') T.thr = Math.max(0, c.value - 0.1);
      else if (c.op === '>=') T.thr = c.value >= 0.8 ? 1 : c.value + 0.1;
      else if (c.op === 'drop') T.thr = Math.max(0, pilot.thrOut - c.value - 0.06);
      else if (c.op === 'rise') T.thr = Math.min(1, pilot.thrOut + c.value + 0.06);
    }
    if (c.field === 'engineRpm') { T.thrMode = 'rpm'; T.rpm = c.op === '<=' ? c.value - 120 : c.op === '>=' ? c.value + 120 : c.value; }
    if (c.field === 'flapRatio') {
      const notches = [0, 0.334, 0.667, 1];
      T.flap = c.op === '>=' ? notches.find((n) => n >= c.value) : c.op === '<=' ? notches.findLast((n) => n <= c.value) : notches.reduce((a, n) => (Math.abs(n - c.value) < Math.abs(a - c.value) ? n : a));
    }
  }

  let vertSet = false;
  const stall = has('stallWarning');
  if (stall?.op === '>=') { T.vert = 'stall'; T.protect = false; vertSet = true; if (thrMode() === 'auto') { T.thrMode = 'fixed'; T.thr = 0.1; } }
  else if (stall) { T.vert = 'pitch'; T.theta = -4; vertSet = true; }

  const pitch = has('pitchDeg');
  if (pitch && !vertSet && !['steady', 'within'].includes(pitch.op)) {
    T.vert = 'pitch'; vertSet = true;
    T.theta = Math.max(-12, Math.min(15, { rise: S.th + pitch.value + 1.5, drop: S.th - pitch.value - 2, near: pitch.value, '>=': pitch.value + 2, '<=': pitch.value - 2 }[pitch.op] ?? S.th));
  }

  const vs = has('verticalSpeedFpm');
  if (vs && !vertSet) {
    vertSet = true;
    if (vs.op === 'abs<=') {
      T.vert = 'alt'; T.alt = P.vert === 'alt' ? P.alt : pilot.alt();
      if (thrMode() !== 'auto' && !has('throttleRatio') && (thrMode() === 'rpm' || thr() < 0.45)) { T.thrMode = 'auto'; T.speed = 100; }
    } else if (vs.op === '>=') {
      T.vert = 'vs'; T.vs = vs.value >= 0 ? Math.max(vs.value + 250, 350) : 0;
      if (vs.value >= 0 && !has('throttleRatio')) { T.thrMode = 'fixed'; T.thr = 1; }
    } else if (vs.op === '<=') {
      if (thrMode() === 'fixed' && thr() <= 0.3) { T.vert = 'ias'; T.speed = 70; } else { T.vert = 'vs'; T.vs = vs.value - 250; }
    } else if (vs.op === 'near') { T.vert = 'vs'; T.vs = vs.value; }
  }

  for (const c of cs.filter((c) => c.field === 'airspeedKt')) {
    const byPitch = () => { if (!stall) { T.vert = 'ias'; } };
    if (c.op === 'near') {
      T.speed = c.value;
      if (has('verticalSpeedFpm', 'near')) T.thrMode = 'auto';
      else if (has('verticalSpeedFpm', 'abs<=') && thrMode() !== 'auto' && !has('throttleRatio')) T.thrMode = 'auto';
      else if (thrMode() !== 'auto') byPitch();
    } else if (c.op === '<=' || c.op === 'drop') {
      T.speed = c.op === '<=' ? c.value - 5 : S.ias - c.value - 4;
      if (thrMode() !== 'auto') byPitch();
    } else if (c.op === '>=' || c.op === 'rise') {
      T.speed = c.op === '>=' ? c.value + 5 : S.ias + c.value + 4;
      if (thrMode() !== 'auto' && !(thr() >= 0.8 && (T.vert ?? P.vert) !== 'ias')) byPitch();
    }
  }

  for (const c of cs) {
    if (c.field === 'heightFtAgl' && c.op === 'near') { T.vert = 'alt'; T.alt = pilot.alt() + (c.value - pilot.aglFt()); }
    if (c.field === 'altitudeFtMsl' && c.op === 'rise') { T.vert = 'alt'; T.alt = pilot.alt() + c.value + 70; }
    if (c.field === 'altitudeFtMsl' && c.op === 'drop') { T.vert = 'alt'; T.alt = pilot.alt() - c.value - 70; }

    if (c.field === 'bankDeg') {
      if (c.op === 'abs<=') { if (c.value <= 10) { T.lat = 'bank'; T.bank = 0; } }
      else { T.lat = 'bank'; T.bank = { absnear: dir * c.value, near: c.value, '>=': c.value + 5, '<=': c.value - 5, 'abs>=': dir * (c.value + 7) }[c.op]; }
    }
    if (c.field === 'yawRateDegS') {
      if (c.op === 'absnear') { T.lat = 'rate'; T.rate = dir * c.value; }
      else if (c.op === 'near') { T.lat = 'rate'; T.rate = c.value; }
      else if (c.op === 'abs<=' && has('bankDeg')) T.rud = 'yaw';
    }
    if (c.field === 'betaDeg') {
      if (c.op === 'abs>=') {
        ctx.betaSign = -(ctx.betaSign ?? -1);
        T.rud = 'beta'; T.beta = ctx.betaSign * (c.value + 2.5);
        if ((T.lat ?? P.lat) === 'hdg' || Math.abs(T.bank ?? P.bank) < 5) { T.lat = 'hdg'; T.hdg = S.psi; }
      } else T.rud = 'coord';
    }
    if (c.field === 'slipDeg') T.rud = 'coord';
    if (c.field === 'rudderPedalRatio') { if (c.op === 'abs>=') { T.rud = 'fixed'; T.pedal = c.value + 0.12; } else T.rud = 'coord'; }
    if (c.field === 'yokeRollRatio') T.lat = 'free';
    if (c.field === 'headingDegTrue' && c.op === 'turned') { T.lat = 'hdg'; T.hdg = (c.other ? ctx.stepEndHdg[c.other] ?? S.psi : S.psi) + c.value; }
    if (c.field === 'headingDegMag' && c.op === 'near') { T.lat = 'hdg'; T.hdg = S.psi + norm(c.value - S.mag); }
    if (c.field === 'carbHeatRatio') ctx.write('sim/cockpit2/engine/actuators/carb_heat_ratio', c.op === '>=' ? 1 : 0, 0);
    if (c.field === 'mixtureRatio' && c.op === 'drop') ctx.write('sim/cockpit2/engine/actuators/mixture_ratio_all', 0.88);
  }
  // A free aileron only lasts for the step that asks for it.
  if (P.lat === 'free' && !T.lat) { T.lat = 'bank'; T.bank = 0; }
  const special = OVERRIDES[exId];
  return { ...T, ...((typeof special === 'function' ? special(ctx.taskId, step.id) : special?.[step.id]) ?? {}) };
}

async function flyExercise(named) {
  const [exId, partList] = named.split(':');
  const spec = specs[exId];
  if (!spec) { say(`## ${exId}: no such exercise`); return; }
  problems = []; speech = 0;
  const ctx = { recoveries: pilot.recoveries ?? 0, stepEndHdg: {}, written: [], write: (name, value, index) => { ctx.written.push(name); set(name, value, index).catch((e) => problems.push('write ' + e.message)); } };
  const result = { exerciseId: exId, skipped: [], steps: [], prompts: [] };
  say(`\n## ${exId}  ${new Date().toISOString()}  fuel=${(await get('sim/flightmodel/weight/m_fuel_total')).toFixed(0)}kg`);
  pilot.log(`## ${exId}`);

  // The parts to fly, in order. An exercise flown in one piece is one part.
  const parts = spec?.parts ?? [];
  const wanted = partList ? partList.split(',').map((id) => parts.find((p) => p.id === id)).filter(Boolean) : parts;
  result.parts = [];
  await page.goto(`${B}/exercises/${exId}`, { waitUntil: 'domcontentloaded' });
  await page.waitForSelector('.recorder'); await W(1000);
  if (parts.length > 1) {
    const picked = await page.evaluate((title) => { const b = [...document.querySelectorAll('.part-choice button')].find((b) => b.textContent.includes(title)); b?.click(); return !!b; }, wanted[0].title);
    say(`picked part ${wanted[0].id}: ${picked}`); await W(300);
  }
  const reposition = !!spec.setUp;
  const pressed = await click(reposition ? 'Reposition and begin' : 'Begin exercise');
  say(`pressed ${reposition ? 'Reposition and begin' : 'Begin exercise'}: ${pressed}`);

  let live, attemptId = null;
  for (let i = 0; i < 120 && !attemptId; i++) { await W(250); live = await api('/live'); attemptId = live.attempt?.exerciseId === exId ? live.attempt.id : null; if (live.setUp && !result.setUp) { result.setUp = live.setUp; pilot.reset(); } }
  if (!attemptId) { say('NO ATTEMPT STARTED', JSON.stringify(live.setUp), await page.evaluate(() => document.querySelector('.recorder .problem')?.textContent ?? '')); result.failed = 'no attempt'; return finishRecord(result); }
  pilot.reset(); cruise();
  say(`set up: ${JSON.stringify(live.setUp)}`);

  {
    let current = null, since = Date.now(), lastPrompt = 0, shot = false, seenLast = 'null';
    const started = Date.now();
    while (true) {
      await W(250);
      live = await api('/live');
      const a = live.attempt;
      if (!a || a.id !== attemptId) { say('attempt ended by itself'); break; }
      for (const p of (live.prompts ?? []).filter((p) => p.number > lastPrompt)) { lastPrompt = p.number; result.prompts.push(p.text); }
      // Every try is graded and the next begins automatically: a try has ended when the "last try" changes. Only a part that fails a system waits, done.
      const ended = a.done || JSON.stringify(a.last ?? null) !== seenLast;
      if (ended) {
        seenLast = JSON.stringify(a.last ?? null);
        const r = a.done ? { partId: a.partId, passed: a.grade.passed, score: a.grade.score } : a.last;
        if (parts.length <= 1) { result.parts.push({ part: r.partId, passed: r.passed, score: r.score }); break; }
        const flown = wanted.findIndex((p) => p.id === r.partId);
        const verdict = await page.evaluate(() => (document.querySelector('.recorder .verdict') ?? document.querySelector('.recorder .last'))?.textContent.trim());
        const failed = a.done ? a.grade.tasks.flatMap((t) => t.checks.filter((c) => c.status === 'fail').map((c) => `${t.taskId}/${c.id}: ${c.actual} (${c.expected})`)) : [];
        say(` PART ${r.partId}: ${verdict} | passed=${r.passed} score=${r.score}${failed.length ? ' | FAILED ' + failed.join('; ') : ''}`);
        result.parts.push({ part: r.partId, passed: r.passed, score: r.score, failed, verdict });
        await page.screenshot({ path: `${out}/${exId}-${r.partId}.png` });
        const next = wanted[flown + 1];
        if (!next) break;
        cruise(); await W(4000);
        // The page goes to a part with its Fly it link, one per part and all alike, so the part is asked for by id.
        if ((await api('/live')).attempt?.partId !== next.id) { say(` going to part ${next.id} over the API`); await fetch(`${B}/api/attempts/${attemptId}/new-try`, { method: 'POST', headers: { 'Content-Type': 'application/json', Origin: B }, body: JSON.stringify({ partId: next.id }) }); }
        current = null; since = Date.now();
        await W(1500);
        continue;
      }
      if (existsSync(`${out}/stop`) || Date.now() - started > 15 * 60000) { say('giving up on this exercise'); result.failed = 'timeout'; break; }

      let found = null;
      const flying = parts.find((p) => p.id === a.partId);
      for (const task of spec.tasks.filter((t) => !flying || flying.tasks.includes(t.id))) {
        const r = a.grade?.tasks.find((t) => t.taskId === task.id);
        if (r?.status === 'complete') continue;
        const step = task.pattern.steps.find((s) => !(r?.milestones ?? []).includes(s.id));
        if (step) found = { task, step };
        break;
      }
      if (!found) continue;
      const key = `${found.task.id}/${found.step.id}`;
      if (key !== current) {
        if (current) { const [, prev] = current.split('/'); ctx.stepEndHdg[prev] = pilot.S.psi; result.steps.push({ step: current, seconds: Math.round((Date.now() - since) / 1000) }); }
        current = key; since = Date.now();
        ctx.taskId = found.task.id;
        const targets = plan(exId, found.step, ctx);
        pilot.aim(targets);
        say(` ${key}: ${found.step.text.slice(0, 60)} -> ${JSON.stringify(targets)}`);
        pilot.log(`STEP ${key} ${JSON.stringify(targets)}`);
        if (!shot && result.steps.length === 2) { shot = true; await page.screenshot({ path: `${out}/${exId}-live.png` }); }
      }
      // Flaps go out only below their limit speeds, whatever the step says.
      if (pilot.T.flap > 0.4 && pilot.S.ias > 84 && pilot.T.thrMode === 'auto') pilot.aim({ speed: Math.min(pilot.T.speed, 78) });
      // Terrain: never hold an altitude that has the ground coming up.
      if (pilot.aglFt() < 450 && pilot.T.vert === 'alt' && !spec.allowGround) pilot.aim({ alt: pilot.T.alt + 150 });

      const step = found.step;
      // A stall that brings no warning is not held: the step is skipped as soon as the aircraft is plainly stalled.
      const stalled = step.conditions?.some((c) => c.field === 'stallWarning' && c.op === '>=') && pilot.S.ias < 47 && Date.now() - since > 3000;
      if (pilot.recoveries > (ctx.recoveries ?? 0)) { ctx.recoveries = pilot.recoveries; result.recoveries = pilot.recoveries; say(` PILOT RECOVERY during ${key}`); }
      const limit = ((step.holdSeconds ?? 0) + (step.minSeconds ?? 0) + (step.until?.length ? 420 : 75) + (current.endsWith('/level') ? 60 : 0)) * 1000;
      if (Date.now() - since > limit || stalled) {
        if (stalled) { say(` no stall warning at ${pilot.S.ias.toFixed(0)} kts`); result.noStallWarning = true; pilot.aim({ vert: 'pitch', theta: -4, protect: true }); }
        const goals = a.grade?.tasks.find((t) => t.taskId === found.task.id)?.current?.goals;
        say(` SKIP ${key} after ${Math.round(limit / 1000)} s. goals=${JSON.stringify(goals)}`);
        result.skipped.push({ step: key, goals });
        const ok = await click('Skip step'); if (!ok) { say('  Skip step button not available'); await fetch(`${B}/api/attempts/${attemptId}/skip-step`, { method: 'POST', headers: { 'Content-Type': 'application/json', Origin: B }, body: JSON.stringify({ taskId: found.task.id, stepId: step.id }) }); }
        since = Date.now(); await W(1500);
      }
    }
    if (current) result.steps.push({ step: current, seconds: Math.round((Date.now() - since) / 1000) });
  }

  cruise();
  for (const name of new Set(ctx.written)) set(name, name.includes('mixture') ? 1 : 0, name.includes('carb') ? 0 : undefined).catch(() => undefined);
  await W(2500);
  await page.screenshot({ path: `${out}/${exId}-done.png` });
  result.panel = await page.evaluate(() => document.querySelector('.recorder')?.innerText.slice(0, 600));
  const ended = await click('End and debrief');
  await page.waitForFunction(() => location.pathname.startsWith('/attempts/'), { timeout: 15000 }).catch(() => problems.push('no navigation to the debrief'));
  await W(5000);
  await page.screenshot({ path: `${out}/${exId}-debrief.png`, fullPage: true });
  result.debriefText = await page.evaluate(() => document.querySelector('main')?.innerText.slice(0, 3000));
  const detail = await api('/attempts/' + attemptId);
  result.attemptId = attemptId; result.ended = ended;
  result.passed = detail.grade?.passed; result.score = detail.grade?.score; result.integrity = detail.grade?.integrity;
  result.checks = detail.grade?.tasks.flatMap((t) => t.checks.map((c) => `${t.taskId}/${c.id}:${c.status}:${c.actual}`));
  result.samples = detail.samples?.length; result.fields = detail.fields?.length;
  return finishRecord(result);
}

function finishRecord(result) {
  result.problems = problems; result.speech = speech;
  appendFileSync(`${out}/results.jsonl`, JSON.stringify(result) + '\n');
  for (const p of result.parts ?? []) say(`   part ${p.part}: passed=${p.passed} score=${p.score} ${p.failed.join('; ')}`);
  say(`RESULT ${result.exerciseId}: passed=${result.passed} score=${result.score} skipped=${result.skipped.map((s) => s.step).join(',') || 'none'} problems=${problems.length} speech=${speech} integrity=${JSON.stringify(result.integrity?.issues)}`);
  for (const c of result.checks ?? []) if (!c.includes(':pass:')) say(`   ${c}`);
  for (const p of problems) say(`   PROBLEM ${p}`);
}

for (const exId of ids) {
  if (existsSync(`${out}/stop`)) break;
  try { await flyExercise(exId); } catch (e) { say(`ERROR in ${exId}: ${e.stack}`); cruise(); }
}
say('ALL DONE, holding level. touch stop to release.');
cruise();
while (!existsSync(`${out}/stop`)) await W(500);
await pilot.stop();
await browser.close();
say('released, override ' + (await get('sim/operation/override/override_joystick')));
process.exit(0);
