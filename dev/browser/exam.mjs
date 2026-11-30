// BASE=http://localhost:4311 node exam.mjs <dir>: sits the stage 1 exam on a temporary school and screenshots each state
// (of C172 PPL: First Solo, or of another course: COURSE=positive-rate-ppl-extreme):
// the exam's opening, a question, a failed result, the retake, the milestone after a pass, and the answers read again.
// It changes the student's progress, so it refuses the real school. Start a temporary one first:
//   dotnet run --project src/PositiveRate.Host -- --Urls=http://localhost:4311 --Storage:DataDir=<tmp> --Connector:Enabled=false
import { readFileSync } from 'node:fs';
import puppeteer from 'puppeteer-core';

const dir = process.argv[2];
const base = process.env.BASE;
if (!dir || !base || base.includes(':4300')) throw new Error('Usage: BASE=<a temporary school> node exam.mjs <dir>');

const course = process.env.COURSE ?? 'positive-rate-ppl';
const exam = JSON.parse(readFileSync(new URL(`../../courses/${course}/exams/stage-01.json`, import.meta.url)));
const syllabus = await (await fetch(`${base}/api/courses/${course}/syllabus`)).json();
// The pages show the course the student is taking, so the temporary school's student takes this one.
const student = await (await fetch(`${base}/api/student`)).json();
await fetch(`${base}/api/student/preferences`, { method: 'PUT', headers: { 'Content-Type': 'application/json', Origin: base }, body: JSON.stringify({ ...student.preferences, activeCourse: course }) });
const stage1 = syllabus.lessons.filter((l) => l.stage === 1);
const milestone = stage1.at(-1).id;
for (const lesson of stage1.slice(0, -1)) {
  await fetch(`${base}/api/courses/${course}/lessons/${lesson.id}`, { method: 'PUT', headers: { 'Content-Type': 'application/json', Origin: base }, body: JSON.stringify({ done: true }) });
}

const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true });
for (const [name, width] of [['phone', 420], ['desk', 1400]]) {
  const page = await (await browser.createBrowserContext()).newPage();
  const errors = [];
  page.on('console', (m) => m.type() === 'error' && errors.push(m.text()));
  await page.setViewport({ width, height: 1000 });
  const shot = (state) => page.screenshot({ path: `${dir}/${name}-${state}.png`, fullPage: true });
  const press = async (text) => {
    const handle = await page.evaluateHandle((t) => [...document.querySelectorAll('button')].find((b) => b.textContent.trim().startsWith(t) || b.querySelector('span:last-child')?.textContent.trim() === t), text);
    await handle.click();
  };
  /** Answers every question, the first `wrong` of them wrongly, and hands in. */
  const sit = async (wrong, shootAs) => {
    for (let i = 0; i < exam.questions.length; i++) {
      await page.waitForFunction((n) => document.querySelector('app-exam-runner .strip b')?.textContent === String(n).padStart(2, '0'), { timeout: 5000 }, i + 1).catch(async (e) => { await shot('stuck'); throw e; });
      const asked = await page.$eval('app-exam-runner h2', (h) => h.textContent.trim());
      const question = exam.questions.find((q) => q.text === asked);
      const picks = question.options.filter((o) => !!o.correct === i >= wrong).slice(0, i >= wrong ? 9 : 1);
      for (const option of picks) await press(option.text);
      if (shootAs && (i === 0 || question.options.filter((o) => o.correct).length > 1)) await shot(`${shootAs}-${i === 0 ? 'first' : 'several'}`);
      await press(i === exam.questions.length - 1 ? 'Hand in' : 'Next');
    }
  };

  await page.goto(`${base}/exercises/${milestone}`, { waitUntil: 'domcontentloaded' });
  if (name === 'phone') {
    await page.waitForSelector('app-exam-runner');
    await page.evaluate(() => document.fonts.ready);
    await shot('1-opening');
    await press('Start the exam');
    // One wrong answer more than the pass mark allows.
    await sit(Math.floor((exam.questions.length * (100 - exam.passPercent)) / 100) + 1, '2-question');
    await page.waitForSelector('app-exam-review');
    await shot('3-not-passed');
    await press('Show the answers');
    await shot('3-not-passed-answers');
    await press('Take the exam again');
    await sit(1);
  }
  await page.waitForSelector('.passed-line .ok');
  await page.evaluate(() => document.fonts.ready);
  await shot('4-milestone');
  await press('#');
  await page.waitForSelector('app-exam-review');
  await press('Show the answers');
  await shot('5-answers');
  const sideways = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  console.log(name, 'scrolls sideways by', sideways, 'console errors', errors);
}
await browser.close();
