// The pictures of the school that the public website shows (web/projects/site/public/shots): real pages of a
// temporary school, never mock-ups. Takes each page whole at desktop width; the crops are cut afterwards
//
// Start a temporary school first and play recorded flights into it, as the test-school skill says. The site presents
// C172 PPL: First Solo alone, so give that school a copy of the courses with that one only (--Courses:Dir=<copy>), and for the
// pictures of its lessons one with C172 PPL: Extreme conditions beside it (site-pictures.mjs <out> '^(failure|crosswind|short-graded)$'):
//   dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:4321 --Storage:DataDir=<tmp> --Connector:Enabled=false --Host:OpenBrowser=false
// node site-pictures.mjs <outDir> [filter-regex]     (BASE=http://localhost:4321)
//
// The in-flight picture needs a recording in progress: FLY=<fixture name> plays that fixture recording in at
// its own speed (ten samples a second) as an attempt at straight-level and takes the in-flight view on the way.
import puppeteer from 'puppeteer-core';
import { mkdirSync, readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import { pretendStudent } from './student.mjs';

const BASE = process.env.BASE ?? 'http://localhost:4321';
const out = process.argv[2];
const filter = process.argv[3] ? new RegExp(process.argv[3]) : null;
mkdirSync(out, { recursive: true });

const syllabus = await (await fetch(BASE + '/api/courses/positive-rate-ppl/syllabus')).json();
const mainIds = syllabus.course.stages.flatMap((s) => s.sections.flatMap((x) => x.lessons));
const EXTREME = 'positive-rate-ppl-extreme';
const extreme = (await (await fetch(BASE + '/api/courses')).json()).courses.some((c) => c.manifest.id === EXTREME);
const book = await (await fetch(BASE + '/api/logbook')).json();
const attempt = (exercise) => book.entries.find((e) => e.exerciseId === exercise)?.id;

const some = { preferences: { welcomed: true }, done: mainIds.slice(0, 7) };
const open = { preferences: { welcomed: true, lockLessons: false }, done: mainIds.slice(0, 7) };
const stage1 = { preferences: { welcomed: true }, done: mainIds.slice(0, mainIds.indexOf('milestone-01')) };

const pages = [
  { name: 'home', url: '/', state: some },
  { name: 'plan', url: '/plan', state: some },
  { name: 'lesson', url: '/exercises/straight-level', state: open },
  { name: 'lesson-graded', url: '/exercises/straight-level/graded', state: open },
  // The lesson that fails a system is in C172 PPL: Extreme conditions: taken only where that course is installed.
  ...(extreme ? [{ name: 'failure', url: '/exercises/engine-failure', state: { ...open, course: EXTREME } }] : []),
  // The same course's crosswind lesson, whose parts each have their own wind, and what its short-field landing is graded on.
  ...(extreme ? [{ name: 'crosswind', url: '/exercises/crosswind-landing', state: { ...open, course: EXTREME } }] : []),
  ...(extreme ? [{ name: 'short-graded', url: '/exercises/short-field/graded', state: { ...open, course: EXTREME }, press: 'Short-field approach and landing' }] : []),
  { name: 'exam', url: '/exercises/milestone-01', state: stage1 },
  { name: 'exam-question', url: '/exercises/milestone-01', state: stage1, press: 'Start the exam' },
  { name: 'practice', url: '/practice', state: some },
  { name: 'checklists', url: '/checklists', state: some },
  { name: 'logbook', url: '/logbook', state: some },
  { name: 'courses', url: '/courses', state: some },
  { name: 'voice', url: '/courses/positive-rate-ppl/voice', state: some },
  ...(attempt('straight-level') ? [{ name: 'debrief', url: `/attempts/${attempt('straight-level')}`, state: open, settle: 9000 }] : []),
  ...(attempt('climb') ? [{ name: 'debrief-climb', url: `/attempts/${attempt('climb')}`, state: open, settle: 9000 }] : []),
];

const browser = await puppeteer.launch({
  executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium',
  headless: true,
  args: ['--hide-scrollbars', '--force-color-profile=srgb', '--mute-audio', '--no-sandbox', '--enable-unsafe-swiftshader'],
});

async function take(name, url, state, settle = 900, press = null) {
  const context = await browser.createBrowserContext();
  const page = await context.newPage();
  await page.setViewport({ width: 1200, height: 900, deviceScaleFactor: 1.5 });
  await page.emulateMediaFeatures([{ name: 'prefers-reduced-motion', value: 'reduce' }]);
  await pretendStudent(page, state);
  await page.goto(BASE + url, { waitUntil: 'domcontentloaded' });
  await page.waitForSelector('main > :not(router-outlet)', { timeout: 10000 });
  await page.evaluate(() => document.fonts.ready);
  await new Promise((r) => setTimeout(r, settle));
  if (press) {
    await page.evaluate((text) => [...document.querySelectorAll('button, [role=tab]')].find((b) => b.textContent.trim() === text || b.textContent.trim().endsWith(text)).click(), press);
    await new Promise((r) => setTimeout(r, 700));
  }
  await page.screenshot({ path: `${out}/${name}.png`, fullPage: true });
  await context.close();
  console.log(name);
}

for (const p of pages) if (!filter || filter.test(p.name)) await take(p.name, p.url, p.state, p.settle, p.press);

if (process.env.FLY && (!filter || filter.test('flying'))) {
  const samples = gunzipSync(readFileSync(new URL(`../../tests/fixtures/recordings/${process.env.FLY}.jsonl.gz`, import.meta.url)))
    .toString().split('\n').filter(Boolean).map((line) => JSON.parse(line));
  const socket = new WebSocket(BASE.replace('http', 'ws') + '/ingest');
  await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
  socket.send(JSON.stringify({ type: 'hello', protocolVersion: 2, source: 'site-pictures.mjs', aircraft: 'Cessna 172' }));
  const send = (sample) => socket.send(JSON.stringify({ type: 'sample', sample }));
  const post = (path) => fetch(BASE + path, { method: 'POST', headers: { 'content-type': 'application/json', origin: BASE }, body: '{}' }).then((r) => (r.status === 204 ? null : r.json()));
  send(samples[0]);
  await new Promise((r) => setTimeout(r, 400));
  const started = await post('/api/courses/positive-rate-ppl/exercises/straight-level/attempts');
  const at = (process.env.FLY_AT ?? '250,450').split(',').map(Number);
  for (let i = 1; i < samples.length; i++) {
    send(samples[i]);
    await new Promise((r) => setTimeout(r, 100));
    if (at.includes(i)) {
      // The flight goes on while the picture is taken, so the page is not waited for long.
      const shot = Promise.all([take(`flying-${i}`, '/fly/straight-level', open, 1500), take(`flying-lesson-${i}`, '/exercises/straight-level', open, 1500)]);
      for (let k = 0; k < 60 && i + 1 < samples.length; k++) { send(samples[++i]); await new Promise((r) => setTimeout(r, 100)); }
      await shot;
    }
  }
  await new Promise((r) => setTimeout(r, 1000));
  await post(`/api/attempts/${started.id}/finish`);
  socket.close();
}

await browser.close();
