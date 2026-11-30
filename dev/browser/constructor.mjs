// BASE=http://localhost:<port> node constructor.mjs <dir>: drives the course constructor on a temporary school and screenshots each state:
// the Courses page's links to it, its first page, a copy started from an installed course (COURSE, default Extreme conditions),
// the course's page, Try in the school, and a new course from the template. It adds courses to the school, so it refuses the real one:
//   dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:<port> --Storage:DataDir=<tmp> --Connector:Enabled=false --Courses:Dir=<a copy of courses/>
import puppeteer from 'puppeteer-core';
import { schoolToChange } from './school.mjs';

const dir = process.argv[2];
if (!dir) throw new Error('Usage: BASE=<a temporary school> node constructor.mjs <dir>');
const base = schoolToChange('constructor.mjs');
if (base.includes(':4300')) throw new Error('constructor.mjs adds courses to the school: use a temporary one.');
const course = process.env.COURSE ?? 'positive-rate-ppl-extreme';
const stamp = Date.now().toString(36);

const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true });
const problems = [];
for (const [name, width] of [['desk', 1400], ['phone', 420]]) {
  const page = await (await browser.createBrowserContext()).newPage();
  page.on('console', (m) => m.type() === 'error' && problems.push(`${name}: ${m.text()}`));
  page.on('dialog', (d) => d.accept());
  await page.setViewport({ width, height: 1000 });
  const shot = async (state) => {
    await page.screenshot({ path: `${dir}/${name}-${state}.png`, fullPage: true });
    if (await page.evaluate(() => document.documentElement.scrollWidth > document.documentElement.clientWidth)) problems.push(`${name}-${state}: scrolls sideways`);
  };
  const press = async (text, selector = 'button, a') => {
    const handle = await page.evaluateHandle((t, s) => [...document.querySelectorAll(s)].find((b) => b.textContent.trim().startsWith(t)), text, selector);
    if (!handle.asElement()) throw new Error(`No "${text}" on ${page.url()}`);
    await handle.asElement().click();
  };
  const text = (selector) => page.$eval(selector, (e) => e.textContent.replace(/\s+/g, ' ').trim());

  await page.goto(`${base}/courses`, { waitUntil: 'networkidle0' });
  await shot('1-courses');
  await page.goto(`${base}/authoring?from=${course}`, { waitUntil: 'networkidle0' });
  await page.waitForSelector('app-start-course');
  await shot('2-start-copy');

  // A copy of an installed course, under its own id.
  const copy = `copy-${name}-${stamp}`;
  await page.type('app-start-course input[type=text]:not(.mono)', `My copy (${name})`);
  // The id has followed the title so far: typed over, it is the author's own.
  await page.$eval('app-start-course input.mono', (input, id) => {
    input.value = id;
    input.dispatchEvent(new Event('input', { bubbles: true }));
  }, copy);
  await press('Start', 'button.primary');
  await page.waitForSelector('app-draft h1');
  await page.waitForSelector('app-draft .tools button.primary');
  await page.waitForSelector('app-course-outline .lessons a');
  await shot('3-copy');
  console.log(name, 'copy:', await text('app-draft .page-head'), '|', await text('app-draft .state'));

  await press('Try in the school');
  await page.waitForFunction(() => document.body.textContent.includes('It is in the school now.'), { timeout: 60000 });
  await shot('4-tried');
  const installed = (await (await fetch(`${base}/api/courses`)).json()).courses.map((c) => c.manifest.id);
  console.log(name, 'in the school after Try:', installed.includes(copy));

  // The syllabus: a stage renamed where it stands, a stage added, a flown lesson added to the first section and moved, each saved as it is made.
  const api = async (path) => (await fetch(`${base}/api/authoring/drafts/${copy}${path}`)).json();
  const onDisk = async (path) => JSON.parse((await api(`/file?path=${path}`)).text);
  const type = async (handle, value) => { await handle.evaluate((e) => { e.focus(); e.select(); }); await handle.type(value); };
  const settled = () => page.waitForFunction(() => !document.body.textContent.includes('Saving…') && !document.querySelector('app-course-outline .add:disabled'), { timeout: 10000 });
  await page.goto(`${base}/authoring/${copy}`, { waitUntil: 'networkidle0' });
  await page.waitForSelector('app-course-outline .lessons a');
  await page.$eval('app-course-outline .stage > header .title', (input, title) => { input.value = title; input.dispatchEvent(new Event('change', { bubbles: true })); }, `Stage one, renamed on ${name}`);
  await settled();
  await press('+ Add a stage');
  await settled();
  await press('+ Add a lesson');
  await page.waitForSelector('app-course-outline .new');
  await shot('4a-adding-a-lesson');
  await page.type('app-course-outline .new input:not(.mono)', `Extra flown ${name}`);
  await press('Add the lesson');
  await page.waitForSelector(`app-course-outline a[href$="/lesson/extra-flown-${name}"]`);
  await settled();
  await page.$eval(`app-course-outline li:has(a[href$="/lesson/extra-flown-${name}"]) button[aria-label="Move the lesson earlier"]`, (b) => b.click());
  await settled();
  const outline = await onDisk('course.json');
  console.log(name, 'stages:', outline.stages.map((s) => `${s.number} ${s.title}`).join(' | '), '| first section:', outline.stages[0].sections[0].lessons.join(', '),
    '| new lesson flown:', (await api('/lessons')).find((l) => l.id === `extra-flown-${name}`)?.flown, '| refused:', (await api('')).problem ?? 'no');
  await shot('4a2-outline-changed');

  // A lesson: its title in the editor, saved, and the course still read; undone and done again.
  await page.$eval('app-course-outline a[href$="/lesson/short-field"]', (a) => a.click());
  await page.waitForSelector('app-lesson app-fields textarea');
  await page.evaluate(() => localStorage.setItem('authoring.view', 'editor'));
  await shot('4b-lesson');
  const field = (label, inside = 'app-lesson') => page.evaluateHandle((l, i) => [...document.querySelectorAll(`${i} .field`)].find((f) => f.querySelector('.eyebrow')?.textContent.trim().startsWith(l))?.querySelector('textarea, input'), label, inside);
  await type((await field('Title')).asElement(), `Short field, edited on ${name}`);
  await press('Save', 'button.primary');
  await page.waitForFunction(() => document.body.textContent.includes('Saved.'), { timeout: 10000 });
  const titleOnDisk = async () => (await onDisk('lessons/short-field.json')).title;
  console.log(name, 'lesson title on disk:', await titleOnDisk(), '| refused:', (await api('')).problem ?? 'no');
  await press('Undo', 'app-draft-history button');
  await page.waitForFunction(() => document.body.textContent.includes('Undone: lessons/short-field.json'), { timeout: 10000 });
  const undone = await titleOnDisk();
  await press('Redo', 'app-draft-history button');
  await page.waitForFunction(() => document.body.textContent.includes('Done again: lessons/short-field.json'), { timeout: 10000 });
  console.log(name, 'undone:', undone, '| done again:', await titleOnDisk(), '| help on hover:', await page.$$eval('app-lesson .helped', (all) => all.length));

  // The exercise: the first task's first step unfolded, its first target compared another way, saved, and the course still read.
  const unfold = (label) => page.evaluate((l) => [...document.querySelectorAll('app-lesson app-block .head')].find((h) => h.querySelector('.what').textContent.trim() === l && h.getAttribute('aria-expanded') === 'false')?.click(), label);
  await unfold('Task 1');
  await page.waitForSelector('app-task-editor');
  await unfold('Step 1');
  await page.waitForSelector('app-task-editor .condition .op');
  await shot('4c-step');
  const lists = await page.$$eval('datalist', (all) => all.map((d) => `${d.id}:${d.options.length}`).join(' '));
  const first = (await onDisk('exercises/short-field.json')).tasks[0].pattern.steps[0].conditions[0];
  await page.select('app-task-editor .condition .op', first.op === '>=' ? '<=' : '>=');
  await press('Save', 'button.primary');
  await page.waitForFunction(() => document.body.textContent.includes('Saved.'), { timeout: 10000 });
  console.log(name, 'lists:', lists, '| condition before:', JSON.stringify(first), '| after:', JSON.stringify((await onDisk('exercises/short-field.json')).tasks[0].pattern.steps[0].conditions[0]), '| refused:', (await api('')).problem ?? 'no');

  // A preset: "hold a value" added to the task, saved, and the course still read. The same id again is refused in words.
  const fill = (label, value) => page.$eval(`app-add-preset .inputs input[aria-label="${label}"]`, (input, v) => { input.value = v; input.dispatchEvent(new Event('input', { bubbles: true })); }, value);
  const preset = async () => {
    await press('+ Add a step from a preset');
    await page.waitForSelector('app-add-preset .presets');
    await press('Hold a value', 'app-add-preset .preset');
    await page.waitForSelector('app-add-preset .inputs input[aria-label="Value"]');
    await fill('Step id', 'preset-speed');
    await fill('Value', '$vy');
  };
  await preset();
  await page.evaluate(() => document.querySelector('app-add-preset').scrollIntoView({ block: 'center' }));
  await shot('4d-preset');
  await press('Add the step', 'app-add-preset button');
  await page.waitForFunction(() => [...document.querySelectorAll('app-task-editor app-block .note')].some((n) => n.textContent.trim() === 'preset-speed'), { timeout: 10000 });
  await press('Save', 'button.primary');
  await page.waitForFunction(() => document.body.textContent.includes('Saved.'), { timeout: 10000 });
  const task = (await onDisk('exercises/short-field.json')).tasks[0];
  console.log(name, 'preset step:', JSON.stringify(task.pattern.steps.at(-1)), '| check:', JSON.stringify(task.checks.at(-1)), '| line:', JSON.stringify(task.guide.at(-1)), '| refused:', (await api('')).problem ?? 'no');
  await preset();
  await press('Add the step', 'app-add-preset button');
  await page.waitForFunction(() => document.body.textContent.includes('Give the step another id'), { timeout: 10000 });
  await press('+ Add a step from a preset');

  // A step added empty, and the preset's step deleted with its check and its line: saved, and the course still read.
  await press('+ Add a step', 'app-task-editor .add');
  await page.waitForFunction(() => [...document.querySelectorAll('app-task-editor app-block .note')].some((n) => n.textContent.trim() === 'step'), { timeout: 10000 });
  await page.evaluate(() => [...document.querySelectorAll('app-task-editor app-block')].find((b) => b.querySelector('.note')?.textContent.trim() === 'preset-speed').querySelector('.act.remove').click());
  await press('Save', 'button.primary');
  await page.waitForFunction(() => document.body.textContent.includes('Saved.'), { timeout: 10000 });
  const then = (await onDisk('exercises/short-field.json')).tasks[0];
  console.log(name, 'steps:', then.pattern.steps.map((s) => s.id).join(', '), '| checks:', then.checks.map((c) => c.id).join(', '), '| last line:', JSON.stringify(then.guide.at(-1)), '| refused:', (await api('')).problem ?? 'no');
  await shot('4e-steps-changed');

  // JSON: one block, then both files, and a change typed there reaches the disk.
  await page.evaluate(() => document.querySelector('app-lesson app-block .act').click());
  await page.waitForSelector('app-lesson app-block app-json-value textarea');
  await shot('4f-block-as-json');
  await press('JSON', '.views button');
  await page.waitForSelector('app-lesson > app-json-value textarea');
  await page.$eval('app-lesson > app-json-value textarea', (area, n) => { area.value = area.value.replace(/"tagline": "[^"]*"/, `"tagline": "Typed as JSON on ${n}."`); area.dispatchEvent(new Event('input', { bubbles: true })); }, name);
  await press('Save', 'button.primary');
  await page.waitForFunction(() => document.body.textContent.includes('Saved.'), { timeout: 10000 });
  console.log(name, 'tagline on disk:', (await onDisk('lessons/short-field.json')).tagline, '| colored pieces:', await page.$$eval('app-json-value pre span.key', (all) => all.length));
  await shot('4g-lesson-json');
  await press('Editor', '.views button');

  for (const file of ['course.json', 'manifest.json', 'variables.json']) {
    await page.goto(`${base}/authoring/${copy}/file?path=${file}`, { waitUntil: 'networkidle0' });
    await page.waitForSelector('app-draft-file app-value-form');
    await shot(`4h-${file.replace(/[/.]/g, '-')}`);
  }

  // The lesson added above deleted from the outline, with its exercise: the course still reads.
  await page.goto(`${base}/authoring/${copy}`, { waitUntil: 'networkidle0' });
  await page.waitForSelector('app-course-outline .lessons a');
  await page.$eval(`app-course-outline button[aria-label="Delete the lesson extra-flown-${name}"]`, (b) => b.click());
  await page.waitForFunction((id) => !document.querySelector(`app-course-outline a[href$="/lesson/${id}"]`), { timeout: 10000 }, `extra-flown-${name}`);
  await settled();
  // The stage added above is empty, and a school refuses a section without a lesson: deleted, the course reads again.
  await page.evaluate(() => [...document.querySelectorAll('app-course-outline .stage > header .act.remove')].at(-1).click());
  await settled();
  console.log(name, 'after deleting the lesson:', (await api('/files')).filter((f) => f.path.includes('extra-flown')).length, 'files of it | refused:', (await api('')).problem ?? 'no');
  // Published: the next version, and only then.
  await press('Publish version');
  await page.waitForFunction(() => /Version \d+ is published/.test(document.body.textContent), { timeout: 60000 });
  await shot('4g-published');
  console.log(name, 'published:', (await (await fetch(`${base}/api/authoring/drafts/${copy}`)).json()).published);

  // A new course from the template.
  await page.goto(`${base}/authoring`, { waitUntil: 'networkidle0' });
  await page.waitForSelector('app-start-course');
  await shot('5-home-with-a-course');
  await page.type('app-start-course input[type=text]:not(.mono)', `Brand new ${name} ${stamp}`);
  await shot('6-start-new');
  await press('Start', 'button.primary');
  await page.waitForSelector('app-draft h1');
  await shot('7-new');
  console.log(name, 'new:', await text('app-draft .page-head'), '|', await text('app-draft .state'));
  await press('Delete the course', 'button.remove');
  await page.waitForSelector('app-authoring-home');
  await shot('8-after-delete');

  // Opened from the page that tried it: the school now shows the copy.
  await page.goto(`${base}/authoring/${copy}`, { waitUntil: 'networkidle0' });
  await page.waitForSelector('app-draft .tools button.primary');
  await press('Try in the school');
  await page.waitForFunction(() => document.body.textContent.includes('It is in the school now.'), { timeout: 60000 });
  await Promise.all([page.waitForNavigation({ waitUntil: 'networkidle0' }), press('Open it in the school')]);
  await shot('9-opened-in-the-school');
  console.log(name, 'opened:', page.url(), '|', (await (await fetch(`${base}/api/student`)).json()).preferences.activeCourse);
}
// Grading a recording again, and a value from the sim: a new course from the template is tried, its level flight is flown by a
// made-up aircraft over /ingest (level at 105 knots and 3,000 ft, as the tests fly it), and the exercise's page then grades that
// recording with the exercise as saved, and takes the airspeed the aircraft reads for a preset.
{
  const id = `regrade-${stamp}`;
  const post = async (path, body) => {
    const r = await fetch(base + path, { method: 'POST', headers: { 'Content-Type': 'application/json', Origin: base }, body: JSON.stringify(body ?? {}) });
    if (!r.ok) throw new Error(`${path}: ${r.status} ${await r.text()}`);
    return r.status === 204 ? null : r.json();
  };
  const live = async () => (await fetch(`${base}/api/live`)).json();
  const until = async (test) => { for (let i = 0; i < 1500; i++) { if (await test()) return; await new Promise((r) => setTimeout(r, 20)); } throw new Error('timeout'); };
  const sample = (t) => ({ simTimeS: t, wallTimeMs: 1_700_000_000_000 + Math.round(t * 1000), pitchDeg: 2, bankDeg: 0, verticalSpeedFpm: 0, airspeedKt: 105, altitudeFtMsl: 3000,
    headingDegTrue: 90, throttleRatio: 0.7, slipDeg: 0, onGround: false, paused: false, simRate: 1, aircraftIcao: 'C172' });
  await post('/api/authoring/drafts', { id, title: 'Graded again' });
  await post(`/api/authoring/drafts/${id}/try`);
  const socket = new WebSocket(base.replace('http', 'ws') + '/ingest');
  await new Promise((resolve, reject) => { socket.onopen = resolve; socket.onerror = reject; });
  socket.send(JSON.stringify({ type: 'hello', protocolVersion: 2, source: 'constructor.mjs', aircraft: 'Made-up Cessna 172' }));
  const fly = async (from, to) => {
    for (let i = Math.round(from * 10) + 1; i <= to * 10; i++) socket.send(JSON.stringify({ type: 'sample', sample: sample(i / 10) }));
    await until(async () => (await live()).simTimeS >= to);
  };
  await fly(0, 2);
  const recording = (await post(`/api/courses/${id}/exercises/straight-and-level/attempts`)).id;
  await fly(2, 62);
  if ((await live()).attempt) await post(`/api/attempts/${recording}/finish`);

  const page = await (await browser.createBrowserContext()).newPage();
  page.on('console', (m) => m.type() === 'error' && problems.push(`regrade: ${m.text()}`));
  await page.setViewport({ width: 1400, height: 1000 });
  await page.goto(`${base}/authoring/${id}/lesson/straight-and-level`, { waitUntil: 'networkidle0' });
  await page.waitForSelector('app-task-editor');
  const head = (label) => page.evaluate((l) => [...document.querySelectorAll('app-lesson app-block .head')].find((h) => h.querySelector('.what').textContent.trim() === l).click(), label);
  await head('Check your work');
  await page.waitForSelector('app-regrade');
  // While the made-up aircraft is connected, a preset's value is taken from it.
  await page.evaluate(() => [...document.querySelectorAll('app-task-editor .add')].find((b) => b.textContent.includes('preset')).click());
  await page.waitForSelector('app-add-preset .presets');
  await page.evaluate(() => [...document.querySelectorAll('app-add-preset .preset')].find((b) => b.textContent.trim() === 'Hold a value').click());
  await page.waitForSelector('app-add-preset .inputs input[aria-label="Value"]');
  await page.evaluate(() => [...document.querySelectorAll('app-add-preset button.capture')][0].click());
  await page.waitForFunction(() => document.querySelector('app-add-preset input[aria-label="Value"]')?.value === '105', { timeout: 10000 });
  await page.waitForSelector('app-regrade .choose button');
  await page.evaluate(() => document.querySelector('app-regrade .choose button').click());
  await page.waitForSelector('app-regrade table tbody tr', { timeout: 20000 });
  await page.screenshot({ path: `${dir}/desk-10-regraded.png`, fullPage: true });
  const read = () => page.$eval('app-regrade', (e) => ({ verdict: e.querySelector('.verdict').textContent.replace(/\s+/g, ' ').trim(), rows: [...e.querySelectorAll('tbody tr')].map((r) => r.textContent.replace(/\s+/g, ' ').trim()) }));
  console.log('regrade, as flown:', JSON.stringify(await read()));

  // The altitude limit made impossible to meet in the file, saved through the API, and graded again: the same flight, another verdict.
  const file = JSON.parse((await (await fetch(`${base}/api/authoring/drafts/${id}/file?path=exercises/straight-and-level.json`)).json()).text);
  file.tasks[0].checks.push({ id: 'fast', type: 'range', label: 'Fast enough', field: 'airspeedKt', min: 110, unit: ' kts', scope: 'hold' });
  await fetch(`${base}/api/authoring/drafts/${id}/file?path=exercises/straight-and-level.json`, { method: 'PUT', headers: { 'Content-Type': 'application/json', Origin: base }, body: JSON.stringify({ text: JSON.stringify(file, null, 2) }) });
  await page.evaluate(() => document.querySelector('app-regrade .choose button').click());
  await page.waitForFunction(() => document.querySelector('app-regrade .verdict')?.textContent.includes('Not passed'), { timeout: 20000 });
  await page.screenshot({ path: `${dir}/desk-11-regraded-stricter.png`, fullPage: true });
  console.log('regrade, with a limit it did not meet:', JSON.stringify(await read()));
  socket.close();
}
await browser.close();
console.log(problems.length ? `Problems:\n${problems.join('\n')}` : 'No console errors, nothing scrolls sideways.');
