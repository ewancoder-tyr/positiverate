// Screenshots of the in-flight view with a pretend recording, since the real one needs a flight in progress.
// node fly.mjs <outDir> [exerciseId]   (LEVEL=3 shows the try flown for a level of the mastery ladder; HELP=0 the step flown without help)
// Takes it at phone, small-window, and desktop width, then the picture drawn for browsers that can only float a video.
import puppeteer from 'puppeteer-core';
import { mkdirSync, writeFileSync } from 'node:fs';

const BASE = process.env.BASE ?? 'http://localhost:4300';
const out = process.argv[2];
const exerciseId = process.argv[3] ?? 'straight-level';
mkdirSync(out, { recursive: true });

const syllabus = await (await fetch(`${BASE}/api/courses/${process.env.COURSE ?? 'positive-rate-ppl'}/syllabus`)).json();
const spec = syllabus.exercises.find((e) => e.exerciseId === exerciseId);
const task = spec.tasks[0];
const step = task.pattern.steps[0];
// Every target gets a reading: the first well outside its margin, the others inside.
const goals = step.conditions.map((c, i) => {
  const margin = c.tol ?? c.value ?? 1;
  const center = c.op === 'near' ? c.value : 0;
  return { field: c.field, op: c.op, value: c.value, tol: c.tol, actual: center + margin * (i === 0 ? 1.4 : 0.3), met: i !== 0 };
});
const state = {
  connected: true,
  flightId: 'pretend',
  aircraft: 'Cessna 172',
  prompts: [],
  control: { held: false, mine: false },
  attempt: {
    id: 'pretend',
    exerciseId,
    elapsedS: 42,
    tryNumber: 1,
    level: Number(process.env.LEVEL ?? 1),
    help: process.env.HELP !== '0' && Number(process.env.LEVEL ?? 1) < 5,
    done: false,
    autoEnd: false,
    guide: [{ taskId: task.id, current: 0, complete: false }],
    grade: { tasks: [{ taskId: task.id, status: 'unfinished', passed: false, score: 0, milestones: [], refs: [], marks: [], checks: [], current: { stepId: step.id, heldS: 0, holdSeconds: step.holdSeconds, elapsedS: 8, goals } }] },
  },
};

const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true, args: ['--hide-scrollbars', '--force-color-profile=srgb', '--mute-audio', '--autoplay-policy=no-user-gesture-required'] });
const problems = [];

async function open(width, height, live) {
  const context = await browser.createBrowserContext();
  const page = await context.newPage();
  await page.setViewport({ width, height, deviceScaleFactor: 2 });
  page.on('console', (m) => m.type() === 'error' && problems.push(m.text()));
  page.on('pageerror', (e) => problems.push(String(e)));
  // The pretend recording: the page's live stream is a WebSocket, which is swapped for one that says this state once.
  if (live) {
    await page.evaluateOnNewDocument((pretend) => {
      window.WebSocket = class {
        constructor() {
          setTimeout(() => this.onmessage?.({ data: pretend }), 0);
        }
        close() {}
      };
    }, JSON.stringify(state));
  }
  await page.goto(`${BASE}/fly/${exerciseId}`, { waitUntil: 'domcontentloaded' });
  await page.waitForSelector('main > :not(router-outlet)');
  // At the top level nothing is judged in sight, so its rows never read live.
  await page.waitForSelector(live && state.attempt.help ? '.goals.live' : '.say');
  await page.evaluate(() => document.fonts.ready);
  return page;
}

for (const [name, width, height, live] of [['phone', 390, 844, true], ['small', 440, 400, true], ['desktop', 1280, 900, true], ['before', 390, 844, false]]) {
  const page = await open(width, height, live);
  await page.screenshot({ path: `${out}/fly-${name}.png`, fullPage: name !== 'small' });
  const wide = await page.evaluate(() => document.documentElement.scrollWidth > window.innerWidth);
  if (wide) problems.push(`${name}: scrolls sideways`);
  await page.close();
}

// The picture: the view drawn into the video that the browser floats. Headless Chromium has no floating window, so only the video is checked.
{
  const page = await open(900, 1300, true);
  await page.evaluate(() => [...document.querySelectorAll('button')].find((b) => b.textContent.trim() === 'Float the overlay').click());
  await page.waitForFunction(() => document.querySelector('video')?.videoWidth > 0, { timeout: 10000 });
  await new Promise((r) => setTimeout(r, 500));
  // A screenshot of the video element comes out blank in headless Chromium: copy a frame of it instead.
  const frame = await page.evaluate(() => {
    const v = document.querySelector('video');
    const c = Object.assign(document.createElement('canvas'), { width: v.videoWidth, height: v.videoHeight });
    c.getContext('2d').drawImage(v, 0, 0);
    return c.toDataURL('image/png').split(',')[1];
  });
  writeFileSync(`${out}/fly-video.png`, Buffer.from(frame, 'base64'));
  console.log('floating:', await page.evaluate(() => !!document.pictureInPictureElement), '| dock:', await page.evaluate(() => document.querySelector('.pip-dock').innerText.replace(/\s+/g, ' ')));
  console.log('video', await page.evaluate(() => { const v = document.querySelector('video'); return `${v.videoWidth}x${v.videoHeight}, audio tracks ${v.srcObject.getAudioTracks().length}`; }));
  await page.close();
}

await browser.close();
console.log(problems.length ? problems.join('\n') : 'no problems');
