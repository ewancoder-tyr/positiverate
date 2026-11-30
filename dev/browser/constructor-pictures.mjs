// BASE=http://localhost:<port> node constructor-pictures.mjs <dir>: takes the pictures of the course constructor that the website's
// For creators page shows, and the Courses page with it, as PNGs at one and a half times their size; they are cut to 1400 wide and
// saved as webp into web/projects/site/public/shots afterwards.
// Every picture is a real page of the school: a copy of C172 PPL: First Solo is started, its straight-and-level lesson opened,
// a recorded flight of that exercise (tests/fixtures/recordings/visual-references-5) is played into the school, and that recording
// is graded again after a limit is tightened. It adds a course being worked on and a recording, so it wants a temporary school:
//   dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:<port> --Storage:DataDir=<tmp> --Connector:Enabled=false --Courses:Dir=<a copy of courses/positive-rate-ppl alone>
// and for the Courses picture the catalog too, as a release has it: --Catalog:Address=https://positiverate.typingrealm.org/catalog/
import { readFileSync } from 'node:fs';
import { gunzipSync } from 'node:zlib';
import puppeteer from 'puppeteer-core';
import { schoolToChange } from './school.mjs';

const out = process.argv[2];
if (!out) throw new Error('Usage: BASE=<a temporary school> node constructor-pictures.mjs <dir>');
const BASE = schoolToChange('constructor-pictures.mjs');
if (BASE.includes(':4300')) throw new Error('constructor-pictures.mjs adds a course and a recording: use a temporary school.');
const [COURSE, DRAFT, EXERCISE] = ['positive-rate-ppl', 'my-first-solo', 'straight-level'];
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const call = async (method, path, body) => {
  const r = await fetch(BASE + path, { method, headers: { 'content-type': 'application/json', origin: BASE }, body: body === undefined ? undefined : JSON.stringify(body) });
  if (!r.ok) throw new Error(`${method} ${path}: ${r.status} ${await r.text()}`);
  return r.status === 204 ? null : r.json();
};
const live = () => call('GET', '/api/live');
const until = async (test) => { for (let i = 0; i < 3000; i++) { if (await test()) return; await sleep(20); } throw new Error('timeout'); };

const browser = await puppeteer.launch({
  executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium',
  headless: true,
  args: ['--hide-scrollbars', '--force-color-profile=srgb', '--mute-audio', '--no-sandbox'],
});
const page = await browser.newPage();
await page.setViewport({ width: 1200, height: 1000, deviceScaleFactor: 1.5 });
await page.emulateMediaFeatures([{ name: 'prefers-reduced-motion', value: 'reduce' }]);
const open = async (path, wait) => {
  await page.goto(BASE + path, { waitUntil: 'networkidle0' });
  await page.waitForSelector(wait, { timeout: 15000 });
  await page.evaluate(() => document.fonts.ready);
  await sleep(500);
};
/** A picture of the page's column from the top of one element to the bottom of another, or to a height given. */
const take = async (name, from, to, height) => {
  const box = await page.evaluate((a, b) => {
    const top = document.querySelector(a).getBoundingClientRect().top + window.scrollY;
    const bottom = b ? document.querySelector(b).getBoundingClientRect().bottom + window.scrollY : null;
    return { top, bottom };
  }, from, to);
  const y = Math.max(0, box.top - 24);
  await page.screenshot({ path: `${out}/${name}.png`, clip: { x: 53, y, width: 1094, height: height ?? box.bottom - y + 24 }, captureBeyondViewport: true });
  console.log(name);
};

// The Courses page as it is before anything is made: every course with Duplicate, and Make a course under them.
await open('/courses', '.course-list');
await take('courses', '.page-head', 'section.make');

// A copy of the course, and a flight of its straight-and-level exercise, flown in the course it was copied from.
await call('POST', '/api/authoring/drafts', { from: COURSE, id: DRAFT, title: 'My first solo course' });
const samples = gunzipSync(readFileSync(new URL('../../tests/fixtures/recordings/visual-references-5.jsonl.gz', import.meta.url))).toString().split('\n').filter(Boolean).map((l) => JSON.parse(l));
const socket = new WebSocket(BASE.replace('http', 'ws') + '/ingest');
await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
socket.send(JSON.stringify({ type: 'hello', protocolVersion: 2, source: 'constructor-pictures.mjs', aircraft: 'Cessna 172' }));
const send = (sample) => socket.send(JSON.stringify({ type: 'sample', sample }));
send(samples[0]);
await until(async () => (await live()).simTimeS >= samples[0].simTimeS);
const recording = (await call('POST', `/api/courses/${COURSE}/exercises/${EXERCISE}/attempts`, {})).id;
for (let i = 1; i < samples.length; i++) send(samples[i]);
await until(async () => (await live()).simTimeS >= samples.at(-1).simTimeS);
if ((await live()).attempt) await call('POST', `/api/attempts/${recording}/finish`);

await open('/authoring', 'app-start-course');
await take('constructor-start', '.page-head', 'section.panel');

await open(`/authoring/${DRAFT}`, 'app-course-outline .lessons a');
await take('constructor-course', '.page-head', null, 1180);

// A lesson's page: the blocks by what their heads say, each unfolded by its own head.
const lesson = `/authoring/${DRAFT}/lesson/${EXERCISE}`;
const unfold = async (label) => {
  await page.evaluate((l) => [...document.querySelectorAll('app-lesson app-block .head')].find((h) => h.querySelector('.what').textContent.trim() === l && h.getAttribute('aria-expanded') === 'false')?.click(), label);
  await sleep(300);
};
const mark = (selector, id) => page.evaluate((s, i) => (document.querySelector(s).id = i), selector, id);
const openLesson = async () => {
  await page.evaluate(() => localStorage.setItem('authoring.view', 'editor'));
  await open(lesson, 'app-lesson app-task-editor');
};

// The task with its first step unfolded to its targets, and the checks under it.
await open('/authoring', 'app-start-course');
await openLesson();
await unfold('Step 1');
await mark('app-lesson app-block:has(app-task-editor)', 'task-for-the-picture');
await take('constructor-form', '#task-for-the-picture', null, 1100);

await openLesson();
await page.evaluate(() => [...document.querySelectorAll('app-task-editor .add')].find((b) => b.textContent.includes('preset')).click());
await page.waitForSelector('app-add-preset .presets');
await page.evaluate(() => [...document.querySelectorAll('app-add-preset .preset')].find((b) => b.textContent.trim() === 'Hold a value').click());
await page.waitForSelector('app-add-preset .inputs input[aria-label="Value"]');
await sleep(300);
await take('constructor-preset', 'app-task-editor .adders', 'app-task-editor .preset');

// The recording graded as flown, then with the altitude limit tightened below what was flown, so one check turns.
const regrade = async () => {
  await openLesson();
  await unfold('Check your work');
  await page.waitForSelector('app-regrade .choose button');
  await mark('app-lesson app-block:has(app-regrade)', 'regrade-for-the-picture');
};
const grade = async () => {
  await page.evaluate(() => document.querySelector('app-regrade .choose button').click());
  await sleep(1500);
  await page.waitForSelector('app-regrade table tbody tr');
  return page.$eval('app-regrade', (e) => ({ verdict: e.querySelector('.verdict').textContent.replace(/\s+/g, ' ').trim(), rows: [...e.querySelectorAll('tbody tr')].map((r) => [...r.cells].map((c) => c.textContent.trim())) }));
};
await regrade();
const flown = await grade();
console.log('as flown:', JSON.stringify(flown));
const altitude = flown.rows.find((r) => r[0] === 'Altitude');
const off = Number(/([\d.]+)/.exec(altitude[2])[1]);
const exercise = JSON.parse((await call('GET', `/api/authoring/drafts/${DRAFT}/file?path=exercises/${EXERCISE}.json`)).text);
const limit = Math.max(5, Math.floor((off * 0.8) / 5) * 5);
exercise.tasks.flatMap((t) => t.checks).find((c) => c.id === 'altitude').limit = limit;
await call('PUT', `/api/authoring/drafts/${DRAFT}/file?path=exercises/${EXERCISE}.json`, { text: JSON.stringify(exercise, null, 2) });
await regrade();
console.log(`altitude limit ${limit} ft (flown ${off} ft off):`, JSON.stringify(await grade()));
await take('constructor-regrade', '#regrade-for-the-picture', '#regrade-for-the-picture');

socket.close();
await browser.close();
