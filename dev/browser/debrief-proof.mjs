// Writes down what the debrief's replay and charts show and ask for, in a form two builds of the web app can be compared by,
// since two runs of the same build differ in the replay's pixels wherever the map comes from the internet.
// For every recording of a temporary school (never the real one: fixture recordings, `dev/regression/feed.mjs`):
//   plain/<n>.json   with the map and the terrain off (nothing from the internet): the requests in order, and at five moments of the
//                    replay every readout (flight readings, forces, weather, surfaces, clock, credit), the timeline's marks, and
//                    every chart's drawing (its SVG), with the canvas as plain/<n>-<moment>.png and each camera as plain/<n>-<view>.png
//   full/<n>.json    as a student has it (satellite, terrain), once the tiles have stopped streaming in: the school's requests in
//                    order, the terrain tiles and the addresses asked of the internet as sorted lists, and the credit
// and for every lesson that has recordings, recordings/<lesson>.json: the requests in order and every chart's drawing.
//   BASE=http://localhost:<port> node debrief-proof.mjs <outDir> [first-n-recordings]
// Then `diff -r` two such folders. The same build twice gives the same files (the canvas pictures included).
import puppeteer from 'puppeteer-core';
import { mkdirSync, writeFileSync } from 'node:fs';
import { pretendStudent } from './student.mjs';

const BASE = process.env.BASE ?? 'http://localhost:4311';
const out = process.argv[2];
const limit = Number(process.argv[3] ?? 1000);
for (const dir of ['plain', 'full', 'recordings']) mkdirSync(`${out}/${dir}`, { recursive: true });

const book = await (await fetch(BASE + '/api/logbook')).json();
const attempts = book.entries.map((e) => ({ id: e.id, exerciseId: e.exerciseId })).slice(0, limit);
const sleep = (ms) => new Promise((r) => setTimeout(r, ms));
const MOMENTS = [0, 0.25, 0.5, 0.75, 1];
const VIEWS = ['Cockpit', 'Free', 'Ailerons', 'Elevator', 'Rudder', 'Chase'];

const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true, args: ['--hide-scrollbars', '--force-color-profile=srgb', '--mute-audio', '--no-sandbox', '--enable-unsafe-swiftshader'] });

/** A page of a pretend student on a device with the given stored choices, with every request written down in the order it was made. */
async function open(path, stored) {
  const context = await browser.createBrowserContext();
  const page = await context.newPage();
  await page.setViewport({ width: 1400, height: 900 });
  await page.emulateMediaFeatures([{ name: 'prefers-reduced-motion', value: 'reduce' }]);
  await page.evaluateOnNewDocument((items) => { for (const [k, v] of Object.entries(items)) localStorage.setItem(k, v); }, stored);
  await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false } });
  const requests = [];
  const statuses = new Map();
  const problems = [];
  page.on('request', (r) => requests.push(r));
  page.on('response', (r) => statuses.set(r.request(), r.status()));
  page.on('console', (m) => { if (m.type() === 'error') problems.push(`console: ${m.text()}`); });
  page.on('pageerror', (e) => problems.push(`error: ${e.message}`));
  await page.goto(BASE + path, { waitUntil: 'domcontentloaded' });
  await page.waitForSelector('main > :not(router-outlet)', { timeout: 10000 });
  await page.evaluate(() => document.fonts.ready);
  const log = () => requests.map((r) => `${r.method()} ${r.url().replace(BASE, '')} ${statuses.get(r) ?? '-'}`);
  return { context, page, log, problems };
}

const seek = (page, share) => page.evaluate((to) => {
  const slider = document.querySelector('.timeline input[type=range]');
  slider.value = String(+slider.min + (+slider.max - +slider.min) * to);
  slider.dispatchEvent(new Event('input', { bubbles: true }));
}, share);

/** Everything the replay says in words and marks at this moment. */
const readouts = (page) => page.evaluate(() => {
  const text = (selector) => [...document.querySelectorAll(selector)].map((e) => e.textContent.replace(/\s+/g, ' ').trim());
  const marks = (selector) => [...document.querySelectorAll(selector)].map((e) => e.getAttribute('style'));
  return {
    hud: text('.replay-hud > div'), forces: text('.replay-forces > div, p.replay-forces'), weather: text('app-replay-weather, .replay-missing'),
    surfaces: text('.replay-surfaces > div'), clock: text('.replay .clock'), credit: text('.replay-credit'), error: text('.replay > p.muted:not(.small)'),
    bands: marks('.timeline .band-mark'), tries: marks('.timeline .try-line'), help: text('.replay > p.small'),
  };
});

/** Every chart on the page as drawn: its caption and its SVG. */
const charts = (page) => page.evaluate(() => [...document.querySelectorAll('app-line-chart')].map((c) => ({
  caption: c.querySelector('figcaption').textContent.replace(/\s+/g, ' ').trim(),
  legend: c.querySelector('.chart-legend')?.textContent.replace(/\s+/g, ' ').trim(),
  svg: c.querySelector('svg').outerHTML.replace(/<!--[^>]*-->/g, ''),
})));

const allProblems = [];
for (const [n, attempt] of attempts.entries()) {
  // Nothing from the internet: the plain ground, the aircraft, the path, and the arrows draw the same every time.
  {
    const { context, page, log, problems } = await open(`/attempts/${attempt.id}`, { 'positiverate.replay.terrain': 'false', 'positiverate.replay.mapOpacity.satellite': '0' });
    const hasReplay = await page.waitForSelector('.replay-canvas canvas', { timeout: 8000 }).then(() => true, () => false);
    await sleep(2500);
    const result = { exerciseId: attempt.exerciseId, hasReplay, moments: [], views: {} };
    if (hasReplay) {
      const canvas = await page.$('.replay-canvas canvas');
      await canvas.scrollIntoView();
      for (const share of MOMENTS) {
        await seek(page, share);
        await sleep(450);
        result.moments.push({ share, ...(await readouts(page)) });
        await canvas.screenshot({ path: `${out}/plain/${n + 1}-${share}.png` });
      }
      await seek(page, 0.5);
      for (const label of VIEWS) {
        await page.evaluate((text) => [...document.querySelectorAll('.replay header .seg button')].find((b) => b.textContent.trim() === text).click(), label);
        await sleep(450);
        await canvas.screenshot({ path: `${out}/plain/${n + 1}-${label.toLowerCase()}.png` });
      }
    } else result.moments.push(await readouts(page));
    // A few fields of All recorded telemetry, each of which asks the school for its series.
    await page.evaluate(() => document.querySelectorAll('details').forEach((d) => (d.open = true)));
    for (const index of [0, 3, 7]) {
      await page.evaluate((i) => document.querySelectorAll('.field-list button')[i]?.click(), index);
      await sleep(300);
    }
    result.charts = await charts(page);
    result.requests = log();
    result.problems = problems;
    allProblems.push(...problems.map((p) => `plain ${n + 1}: ${p}`));
    writeFileSync(`${out}/plain/${n + 1}.json`, JSON.stringify(result, null, 1));
    await context.close();
  }
  // As a student has it: photographs and terrain, some of it from the internet, so the order of tiles is not the same twice.
  {
    const { context, page, log, problems } = await open(`/attempts/${attempt.id}`, {});
    await page.waitForSelector('.replay-canvas canvas', { timeout: 8000 }).catch(() => undefined);
    // The tiles stream in for a while: wait until nothing more has been asked for in three seconds.
    for (let asked = -1, waited = 0; waited < 60 && asked !== log().length; waited += 3) {
      asked = log().length;
      await sleep(3000);
    }
    const requests = log();
    const own = requests.filter((r) => r.split(' ')[1].startsWith('/'));
    const result = {
      exerciseId: attempt.exerciseId,
      school: own.filter((r) => !r.includes('/api/terrain/')),
      terrain: own.filter((r) => r.includes('/api/terrain/')).sort(),
      internet: requests.filter((r) => !r.split(' ')[1].startsWith('/')).map((r) => r.replace(/ \S+$/, '')).sort(),
      ...(await readouts(page)),
      problems,
    };
    writeFileSync(`${out}/full/${n + 1}.json`, JSON.stringify(result, null, 1));
    await context.close();
  }
  console.log(n + 1, attempt.exerciseId);
}

for (const lesson of [...new Set(attempts.map((a) => a.exerciseId))]) {
  const { context, page, log, problems } = await open(`/exercises/${lesson}/recordings`, {});
  await sleep(2500);
  writeFileSync(`${out}/recordings/${lesson}.json`, JSON.stringify({ charts: await charts(page), requests: log(), problems }, null, 1));
  allProblems.push(...problems.map((p) => `recordings ${lesson}: ${p}`));
  await context.close();
}
await browser.close();
writeFileSync(`${out}/problems.txt`, allProblems.join('\n') + '\n');
console.log(`Problems: ${allProblems.length}`);
