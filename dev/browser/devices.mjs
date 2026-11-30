// Two devices on the real school: a desktop on localhost and a tablet on the network address.
// The school must listen on the network for that (--Urls=http://*:<port>): by default it answers on this computer alone.
// Checks that a done tick made on one shows on the other, and that taking control on the tablet makes the desktop read-only.
// It ticks the first lesson and unticks it again, and releases the controls, so the student's progress ends as it began.
// BASE=<school> node devices.mjs <outDir> [tabletBase]   (it ticks and unticks a lesson there, so it takes no school by default: school.mjs)
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';
import { schoolToChange } from './school.mjs';

const out = process.argv[2];
const DESKTOP = schoolToChange('devices.mjs');
const TABLET = process.argv[3] ?? (await (await fetch(DESKTOP + '/api/devices')).json()).urls[0];
const TABLET_AGENT = 'Mozilla/5.0 (Linux; Android 14; SM-X710) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0.0.0 Safari/537.36';
mkdirSync(out, { recursive: true });

const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true, args: ['--hide-scrollbars', '--mute-audio'] });
let failed = false;
const check = (what, ok) => { console.log(ok ? 'ok  ' : 'FAIL', what); failed ||= !ok; };

async function device(base, viewport, agent) {
  const page = await (await browser.createBrowserContext()).newPage();
  await page.setViewport(viewport);
  if (agent) await page.setUserAgent(agent);
  page.on('console', (m) => { if (m.type() === 'error') console.log('CONSOLE', base, m.text()); });
  page.goTo = async (path) => {
    await page.goto(base + path, { waitUntil: 'domcontentloaded' });
    await page.waitForSelector('main > :not(router-outlet)');
  };
  page.text = (selector) => page.$eval(selector, (e) => e.textContent.trim()).catch(() => null);
  page.until = (fn, ...args) => page.waitForFunction(fn, { timeout: 5000 }, ...args).then(() => true, () => false);
  return page;
}

const desktop = await device(DESKTOP, { width: 1400, height: 900 });
const tablet = await device(TABLET, { width: 820, height: 1180 }, TABLET_AGENT);
console.log('desktop', DESKTOP, 'tablet', TABLET);

const before = await (await fetch(DESKTOP + '/api/student')).json();
await desktop.goTo('/plan/1');
await tablet.goTo('/plan/1');
const firstOn = () => document.querySelector('button.check').classList.contains('on');
const wasDone = await desktop.evaluate(firstOn);

await desktop.click('button.check');
check('a tick made on the desktop shows on the tablet', await tablet.until((was) => document.querySelector('button.check').classList.contains('on') !== was, wasDone));
check('and in the tablet\'s count at the top', await tablet.until((n) => !document.querySelector('.count').textContent.startsWith(n + '/'), Object.keys(before.done).length));
await tablet.click('button.check');
check('unticked on the tablet, it is unticked on the desktop', await desktop.until((was) => document.querySelector('button.check').classList.contains('on') === was, wasDone));

check('both offer the controls', (await desktop.text('.control')) === 'Take control' && (await tablet.text('.control')) === 'Take control');
try {
  await tablet.click('button.control');
  check('the tablet has them', await tablet.until(() => document.querySelector('.control').textContent === 'In control · Release'));
  check('the desktop is read-only', await desktop.until(() => document.querySelector('.control').textContent === 'Read-only'));
  check('and says who has them', (await desktop.$eval('.control', (e) => e.title)).includes('an Android tablet'));
  check('its tick boxes are off', await desktop.until(() => document.querySelector('button.check').disabled));
  const refused = await desktop.evaluate(() => fetch('/api/courses/positive-rate-ppl/exercises/straight-level/setup', { method: 'POST' }).then(async (r) => `${r.status} ${(await r.json()).error}`));
  check(`the server refuses the desktop a reposition (${refused})`, refused.startsWith('403'));
  // The first lesson not done is always open, whatever the student's progress.
  const syllabus = await (await fetch(DESKTOP + '/api/courses/positive-rate-ppl/syllabus')).json();
  const flown = new Set(syllabus.exercises.map((e) => e.exerciseId));
  const next = syllabus.lessons.find((l) => !before.done[l.id]);
  if (next && flown.has(next.id)) {
    await desktop.goTo('/exercises/' + next.id);
    check('the lesson page says it is read-only', await desktop.until(() => document.querySelector('.recorder')?.textContent.includes('Read-only: the controls are with an Android tablet.')));
  }
  await desktop.screenshot({ path: `${out}/desktop-read-only.png` });
  await desktop.goTo('/profile');
  await desktop.screenshot({ path: `${out}/desktop-profile.png`, fullPage: true });
  await tablet.screenshot({ path: `${out}/tablet-in-control.png` });
} finally {
  // Whatever went wrong, the controls go back: otherwise every other device stays read-only until the school is restarted.
  await tablet.evaluate(() => fetch('/api/control/release', { method: 'POST' }));
}
check('released on the tablet, the desktop can take them again', await desktop.until(() => document.querySelector('.control').textContent === 'Take control'));
await tablet.goTo('/profile');
await tablet.screenshot({ path: `${out}/tablet-profile.png`, fullPage: true });
const phone = await device(TABLET, { width: 390, height: 844 });
await phone.goTo('/');
await phone.screenshot({ path: `${out}/phone-home.png` });

const after = await (await fetch(DESKTOP + '/api/student')).json();
check('progress ends as it began', JSON.stringify(Object.keys(after.done).sort()) === JSON.stringify(Object.keys(before.done).sort()));
check('nobody is left holding the controls', !(await (await fetch(DESKTOP + '/api/live')).json()).control.held);
await browser.close();
process.exit(failed ? 1 : 0);
