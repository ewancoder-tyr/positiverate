// node checklists.mjs <dir>: marks some lines on the Checklists page and screenshots it, quick and full,
// at desktop and phone width, and as it would print (where no marks may show).
import puppeteer from 'puppeteer-core';
import { pretendStudent } from './student.mjs';

const dir = process.argv[2];
const base = process.env.BASE ?? 'http://localhost:4300';
const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true });
for (const [name, width] of [['desk', 1400], ['phone', 420]]) {
  const context = await browser.createBrowserContext();
  const page = await context.newPage();
  const errors = [];
  page.on('console', (m) => m.type() === 'error' && errors.push(m.text()));
  await page.setViewport({ width, height: 900 });
  await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false } });
  await page.goto(`${base}/checklists`, { waitUntil: 'domcontentloaded' });
  await page.waitForSelector('.item');
  await page.evaluate(() => document.fonts.ready);
  const items = await page.$$('.item');
  for (const i of [0, 1, 2, 3, 4, 5, 7, 12]) await items[i].click();
  await page.screenshot({ path: `${dir}/${name}-folded.png` });
  await items[9].hover();
  await page.screenshot({ path: `${dir}/${name}-quick.png` });
  const sideways = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
  await (await page.$$('.seg button'))[1].click();
  await page.waitForSelector('.lists.detailed');
  const full = await page.$$('.item');
  for (const i of [0, 1, 4]) await full[i].click();
  await page.screenshot({ path: `${dir}/${name}-full.png` });
  await page.emulateMediaType('print');
  await page.screenshot({ path: `${dir}/${name}-print.png` });
  console.log(name, 'scrolls sideways by', sideways, 'console errors', errors);
  await context.close();
}
await browser.close();
