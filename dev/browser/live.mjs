// Flies one exercise through the real UI: Reposition and begin, watch the live panel, End and debrief.
// BASE=<school> node live.mjs <exerciseId> <outDir> <seconds> [pilot] [try@<s>] [skip@<s>]
// It records a flight in that school, so it takes no school by default (school.mjs).
// It teleports the aircraft. With `pilot`, dev/sim-pilot flies level and takes over the controls until the end:
// set PILOT_DIR to a folder for its log. Needs dev/sim-pilot/xp.mjs either way. An engine that isn't running stays off, so start it first.
import puppeteer from 'puppeteer-core';
import { pretendStudent } from './student.mjs';
import { schoolToChange } from './school.mjs';
import { spawn } from 'node:child_process';
import { writeFileSync, mkdirSync } from 'node:fs';
import { get } from '../sim-pilot/xp.mjs';
const [ex, out, secs, ...flags] = process.argv.slice(2);
const PILOT = flags.includes('pilot');
const at = (k) => Number(flags.find((f) => f.startsWith(k + '@'))?.split('@')[1] ?? -1);
const W = (ms) => new Promise((r) => setTimeout(r, ms));
mkdirSync(out, { recursive: true });
const pilotDir = process.env.PILOT_DIR;
const B = schoolToChange('live.mjs');
const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true, args: ['--hide-scrollbars', '--mute-audio', '--autoplay-policy=no-user-gesture-required'] });
const page = await browser.newPage();
await page.setViewport({ width: 1400, height: 900 });
await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false } });
const speech = [];
page.on('dialog', (d) => { console.log('DIALOG', d.message().split('\n')[0]); d.accept(); });
page.on('console', (m) => { if (m.type() === 'error') console.log('CONSOLE', m.text()); });
page.on('pageerror', (e) => console.log('PAGEERROR', e.message));
page.on('response', (r) => { if (r.url().includes('/api/speech')) speech.push(`${r.status()} ${decodeURIComponent(r.url().split('text=')[1]).slice(0, 70)}`); else if (r.status() >= 400) console.log('HTTP', r.status(), r.url()); });
await page.goto(`${B}/exercises/${ex}`, { waitUntil: 'domcontentloaded' });
await page.waitForSelector('.recorder'); await W(1200);
const click = (text) => page.evaluate((text) => { const b = [...document.querySelectorAll('button')].find((b) => b.textContent.trim() === text); b?.click(); return !!b && !b.disabled; }, text);
const sim = async () => `agl=${((await get('sim/flightmodel/position/y_agl')) * 3.28084).toFixed(0)}ft ias=${(await get('sim/flightmodel/position/indicated_airspeed')).toFixed(0)} hdg=${(await get('sim/flightmodel/position/mag_psi')).toFixed(0)} flap=${(await get('sim/cockpit2/controls/flap_ratio')).toFixed(2)} gnd=${await get('sim/flightmodel/failures/onground_any')} paused=${await get('sim/time/paused')}`;
console.log('BEFORE', await sim(), JSON.stringify(await (await fetch(B + '/api/live')).json()).slice(0, 400));

await page.screenshot({ path: `${out}/${ex}-0-before.png` });
// A parked lesson has no Reposition: its set-up button is Start the engine and begin.
console.log('clicked', (await click('Reposition and begin')) || (await click('Start the engine and begin')));
let pilot;
const t0 = Date.now(); let shot = 1, tried = false, skipped = false, lastPrompt = '';
while ((Date.now() - t0) / 1000 < Number(secs)) {
  await W(1000);
  const t = (Date.now() - t0) / 1000;
  const live = await (await fetch(B + '/api/live')).json();
  if (PILOT && !pilot && live.attempt) { writeFileSync(`${pilotDir}/cmd.json`, '{"bank":0}'); pilot = spawn('node', [new URL('../sim-pilot/fly.mjs', import.meta.url).pathname, pilotDir, 'hold'], { stdio: 'ignore' }); console.log('PILOT started'); }
  const g = live.attempt?.guide?.[0];
  const prompt = live.prompts?.at(-1)?.text ?? '';
  if (prompt !== lastPrompt) { lastPrompt = prompt; console.log(`t=${t.toFixed(0)} PROMPT "${prompt}"`); }
  if (Math.round(t) % 5 === 0) console.log(`t=${t.toFixed(0)} ${await sim()} | setUp=${JSON.stringify(live.setUp)} apt=${live.airportIdent}/${live.runwayName} cl=${live.centerlineOffsetM?.toFixed(0)} attempt=${!!live.attempt} try=${live.attempt?.tryNumber} step=${g?.current} done=${live.attempt?.done} cur=${JSON.stringify(live.attempt?.grade?.tasks?.[0]?.current)?.slice(0, 260)}`);
  if ([8, 20, 40, 70].includes(Math.round(t)) ) await page.screenshot({ path: `${out}/${ex}-${shot++}-t${Math.round(t)}.png`, fullPage: false });
  if (!tried && at('try') > 0 && t >= at('try')) { tried = true; console.log('Another try', await click('Another try')); }
  if (!skipped && at('skip') > 0 && t >= at('skip')) { skipped = true; console.log('Skip step', await click('Skip step')); }
}
await page.screenshot({ path: `${out}/${ex}-8-end-full.png`, fullPage: true });
console.log('End', await click('End and debrief'));
await page.waitForFunction(() => location.pathname.startsWith('/attempts/'), { timeout: 15000 }).catch((e) => console.log('NO NAVIGATION', e.message));
await W(4000);
console.log('URL', page.url());
await page.screenshot({ path: `${out}/${ex}-9-debrief.png`, fullPage: true });
if (pilot) { writeFileSync(`${pilotDir}/stop`, ''); await W(2500); }
console.log('SPEECH', speech.join(' | '));
console.log('AFTER', await sim(), 'override', await get('sim/operation/override/override_joystick'));
await browser.close();
process.exit(0);
