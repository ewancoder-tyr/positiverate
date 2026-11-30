// Screenshots of every page of the web app, in several progress states and two widths.
// node shots.mjs <outDir> [filter-regex] [--all]
import puppeteer from 'puppeteer-core';
import { mkdirSync, writeFileSync } from 'node:fs';
import { pretendStudent } from './student.mjs';

const BASE = process.env.BASE ?? 'http://localhost:4300';
const out = process.argv[2];
const filter = process.argv[3] && !process.argv[3].startsWith('--') ? new RegExp(process.argv[3]) : null;
const ALL = process.argv.includes('--all');
mkdirSync(out, { recursive: true });

// The course on the pages: C172 PPL: First Solo, or another by COURSE=positive-rate-ppl-extreme.
const COURSE = process.env.COURSE ?? 'positive-rate-ppl';
const syllabus = await (await fetch(`${BASE}/api/courses/${COURSE}/syllabus`)).json();
const course = syllabus.course;
const lessons = syllabus.lessons;
const mainIds = course.stages.flatMap((s) => s.sections.flatMap((x) => x.lessons));

const STATES = {
  fresh: {},
  mid: { preferences: { welcomed: true }, done: mainIds.slice(0, 7) },
  open: { preferences: { welcomed: true, lockLessons: false }, done: mainIds.slice(0, 7) },
  all: { preferences: { welcomed: true }, done: mainIds },
  stage1: { preferences: { welcomed: true }, done: mainIds.slice(0, mainIds.indexOf('milestone-01')) },
};

const click = (text, scope = 'button') => async (page) => {
  const done = await page.evaluate((text, scope) => {
    const el = [...document.querySelectorAll(scope)].find((b) => b.textContent.trim() === text);
    el?.click();
    return !!el;
  }, text, scope);
  if (!done) throw new Error(`nothing to click: ${text}`);
};
const openDetails = async (page) => page.evaluate(() => document.querySelectorAll('details').forEach((d) => (d.open = true)));

const shots = [
  { name: 'home-fresh', url: '/', state: 'fresh' },
  { name: 'home-mid', url: '/', state: 'mid' },
  { name: 'home-mid-tour', url: '/', state: 'mid', act: [click('How it works')] },
  { name: 'home-all', url: '/', state: 'all' },
  { name: 'plan-fresh', url: '/plan', state: 'fresh' },
  { name: 'plan-mid', url: '/plan', state: 'mid' },
  { name: 'plan-all', url: '/plan', state: 'all' },
  ...course.stages.map((s) => ({ name: `stage-${s.number}-mid`, url: `/plan/${s.number}`, state: 'mid' })),
  { name: 'stage-1-open', url: '/plan/1', state: 'open' },
  { name: 'stage-1-all', url: '/plan/1', state: 'all' },
  { name: 'stage-1-here', url: `/plan/1#ex-${mainIds[2]}`, state: 'mid' },
  { name: 'stage-4-knowledge', url: '/plan/4', state: 'open', act: [click('Knowledge')] },
  { name: 'stage-2-hide-done', url: '/plan/2', state: 'mid', act: [click('Maneuvers'), async (p) => p.click('.toggle input')] },
  { name: 'stage-missing', url: '/plan/99', state: 'mid' },
  { name: 'milestone-1', url: '/exercises/milestone-01', state: 'stage1' },
  { name: 'milestone-1-locked', url: '/exercises/milestone-01', state: 'mid' },
  { name: 'milestone-1-unfinished', url: '/exercises/milestone-01', state: 'open' },
  { name: 'milestone-last', url: `/exercises/${mainIds.at(-1)}`, state: 'all' },
  { name: 'milestone-stage-list', url: '/plan/1', state: 'stage1' },
  { name: 'welcome-fresh', url: '/welcome', state: 'fresh' },
  { name: 'welcome-mid', url: '/welcome', state: 'mid' },
  { name: 'theory', url: '/theory', state: 'mid' },
  { name: 'theory-missing', url: '/theory/nope', state: 'mid' },
  { name: 'reference', url: '/reference', state: 'mid' },
  { name: 'checklists-quick', url: '/checklists', state: 'mid' },
  { name: 'checklists-full', url: '/checklists', state: 'mid', act: [click('Full')] },
  { name: 'checklists-quick-print-a4', url: '/checklists', state: 'mid', media: 'print' },
  { name: 'checklists-full-print-a4', url: '/checklists', state: 'mid', media: 'print', act: [click('Full')] },
  { name: 'logbook', url: '/logbook', state: 'mid' },
  { name: 'courses', url: '/courses', state: 'mid' },
  { name: 'course-voice', url: `/courses/${syllabus.manifest.id}/voice`, state: 'mid' },
  { name: 'profile', url: '/profile', state: 'mid' },
  { name: 'exercise-locked', url: `/exercises/${mainIds[20]}`, state: 'mid' },
  { name: 'exercise-missing', url: '/exercises/nope', state: 'mid' },
  { name: 'exercise-done', url: `/exercises/${mainIds[2]}`, state: 'mid' },
  { name: 'exercise-next', url: `/exercises/${mainIds[7]}`, state: 'mid' },
  { name: 'exercise-details-open', url: `/exercises/${mainIds[7]}`, state: 'mid', act: [openDetails] },
  { name: 'fly-idle', url: '/fly', state: 'mid' },
  { name: 'fly-lesson', url: '/fly/straight-level', state: 'mid' },
  { name: 'attempt-missing', url: '/attempts/nope', state: 'mid' },
  { name: 'ex-controls-graded', url: '/exercises/controls/graded', state: 'open' },
  { name: 'ex-controls-recordings', url: '/exercises/controls/recordings', state: 'open' },
];

// A few lessons of each kind, from whichever course is on show: the ones it does not have are passed over.
const some = ['controls', 'level-turn', 'adv-steep-turn', 'ground-check', 'adv-pave', 'adv-q-metar', 'adv-engine-failure', mainIds[0], mainIds[mainIds.length - 1]];
const pick = ALL ? lessons.map((l) => l.id) : some.filter((id) => lessons.some((l) => l.id === id));
for (const id of [...new Set(pick)]) shots.push({ name: `ex-${id}`, url: `/exercises/${id}`, state: 'open' });

// Theory topics are compiled into the app, so their links are read from the list page.
const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true, args: ['--hide-scrollbars', '--force-color-profile=srgb', '--mute-audio'] });
{
  const page = await browser.newPage();
  // Every page holds the live stream open, so the network never goes idle: wait for the list itself.
  await page.goto(BASE + '/theory', { waitUntil: 'domcontentloaded' });
  await page.waitForSelector('main > :not(router-outlet)');
  // With the Theory pages switched off (web/projects/school/src/app/features.ts) the address leads Home, and there are no topics to shoot.
  const topics = await page.evaluate(() => [...document.querySelectorAll('a.link-card')].map((a) => a.getAttribute('href')).filter((h) => h?.startsWith('/theory/')));
  await page.close();
  for (const t of ALL ? topics : topics.slice(0, 3)) shots.push({ name: `theory-${t.split('/').pop()}`, url: t, state: 'mid' });
}

// Debriefs of whatever has been recorded.
const book = await (await fetch(BASE + '/api/logbook')).json();
// Every logbook entry is a recording.
const attempts = book.entries.map((e) => e.id);
attempts.forEach((id, i) => {
  shots.push({ name: `attempt-${i + 1}`, url: `/attempts/${id}`, state: 'mid', settle: 2500, replay: true });
  if (i === 0) shots.push({ name: `attempt-${i + 1}-telemetry`, url: `/attempts/${id}`, state: 'mid', settle: 2500, replay: true, act: [async (p) => p.$eval('.analyze-toggle input', (box) => box.checked || box.click()), openDetails, async (p) => { await p.click('.field-list button'); await new Promise((r) => setTimeout(r, 600)); }] });
});

const VIEWPORTS = { desktop: { width: 1400, height: 900 }, phone: { width: 420, height: 880 } };
const problems = [];

for (const [vname, viewport] of Object.entries(VIEWPORTS)) {
  for (const shot of shots) {
    const name = `${vname}-${shot.name}`;
    if (filter && !filter.test(name)) continue;
    const context = await browser.createBrowserContext();
    const page = await context.newPage();
    await page.setViewport(viewport);
    await page.emulateMediaFeatures([{ name: 'prefers-reduced-motion', value: 'reduce' }]);
    await pretendStudent(page, { ...STATES[shot.state], course: COURSE });
    page.on('console', (m) => { if (m.type() === 'error') problems.push(`${name}: console: ${m.text()}`); });
    page.on('pageerror', (e) => problems.push(`${name}: error: ${e.message}`));
    page.on('response', (r) => { if (r.status() >= 400 && !/attempts\/nope/.test(r.url())) problems.push(`${name}: ${r.status()} ${r.url()}`); });
    try {
      // The live stream never ends, so the network is never idle for long: wait for the page itself.
      await page.goto(BASE + shot.url, { waitUntil: 'domcontentloaded' });
      await page.waitForSelector('main > :not(router-outlet)', { timeout: 10000 });
      await page.evaluate(() => document.fonts.ready);
      await new Promise((r) => setTimeout(r, shot.settle ?? 700));
      for (const act of shot.act ?? []) { await act(page); await new Promise((r) => setTimeout(r, 250)); }
      if (shot.media) await page.emulateMediaType(shot.media);
      // The 3D replay draws map tiles from the internet, so it is blanked where two runs are compared.
      if (shot.replay && process.env.MASK) await page.addStyleTag({ content: '.replay-canvas canvas { visibility: hidden !important; }' });
      await page.addStyleTag({ content: '*, *::before, *::after { transition: none !important; animation: none !important; caret-color: transparent !important; }' });
      await new Promise((r) => setTimeout(r, 150));
      const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
      if (overflow > 1 && !shot.media) problems.push(`${name}: page scrolls sideways by ${overflow}px`);
      await page.screenshot({ path: `${out}/${name}.png`, fullPage: true });
    } catch (e) {
      problems.push(`${name}: FAILED ${e.message}`);
    }
    await context.close();
  }
}
await browser.close();
writeFileSync(`${out}/problems.txt`, problems.join('\n') + '\n');
console.log(`${shots.length} shots per width. Problems: ${problems.length}`);
console.log(problems.slice(0, 40).join('\n'));
