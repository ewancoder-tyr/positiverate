// Screenshots the built app on a phone and a tablet, with some lines marked, and reports what would be a defect
// anywhere: a page that scrolls sideways, an error in the console.
//   npm run build && npm run shots -- <folder>
// Needs `npm install` in dev/ once, and Chromium (CHROMIUM names it; /usr/bin/chromium by default).
import { mkdirSync } from 'node:fs';
import { join } from 'node:path';
import puppeteer from 'puppeteer-core';
import { serve } from './serve.mjs';

const dir = process.argv[2];
if (!dir) throw new Error('Usage: node dev/shots.mjs <folder>');
mkdirSync(dir, { recursive: true });

const PORT = 4312;
const base = `http://localhost:${PORT}`;
const server = await serve(PORT);
const browser = await puppeteer.launch({
  executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium',
  headless: true,
});

const DEVICES = [
  ['phone', 390, 844],
  ['tablet', 820, 1180],
];

for (const [device, width, height] of DEVICES) {
  const context = await browser.createBrowserContext();
  const page = await context.newPage();
  const errors = [];
  page.on('console', (message) => message.type() === 'error' && errors.push(message.text()));
  page.on('pageerror', (error) => errors.push(String(error)));
  await page.setViewport({ width, height, deviceScaleFactor: 2, isMobile: true, hasTouch: true });
  const sideways = [];
  const settle = () => new Promise((resolve) => setTimeout(resolve, 600));
  const shot = async (name) => {
    await page.evaluate(() => document.fonts.ready);
    const over = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    if (over > 0) sideways.push(`${name} by ${over}px`);
    await page.screenshot({ path: join(dir, `${device}-${name}.png`) });
  };
  const tap = async (selector, index = 0) => (await page.$$(selector))[index].tap();

  await page.goto(`${base}/c172s/quick`, { waitUntil: 'networkidle0' });
  await page.waitForSelector('.line');
  await shot('quick');
  for (const index of [0, 1, 2]) await tap('.line', index);
  await shot('quick-marked');
  await tap('.list-actions button:last-child');
  await settle();
  await shot('quick-next-list');

  await page.goto(`${base}/c172s/full/run-up?variant=steam`, { waitUntil: 'networkidle0' });
  await page.waitForSelector('.line');
  await tap('.more');
  await settle();
  await shot('full-one-line-told');
  await tap('.bar');
  await shot('full-details');

  await tap('.bar', 1);
  await page.waitForSelector('app-checklist-editor .name');
  await tap('app-checklist-editor .name');
  await page.waitForSelector('app-checklist-editor .more');
  await tap('app-checklist-editor .more');
  await settle();
  await (await page.$('app-checklist-editor .list.open')).scrollIntoView();
  await shot('full-editing');

  await page.goto(base, { waitUntil: 'networkidle0' });
  await page.waitForSelector('.aircraft');
  await shot('home');

  console.log(
    device,
    'scrolls sideways:',
    sideways.length ? sideways : 'nowhere',
    '| console errors:',
    errors.length ? errors : 'none',
  );
  await context.close();
}

await browser.close();
server.close();
