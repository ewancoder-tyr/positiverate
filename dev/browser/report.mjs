// Makes a problem report through the real dialog, on a debrief and on a phone, and saves the file.
//   BASE=http://localhost:<port> node report.mjs <dir> <attemptId>
// Writes dialog.png, dialog-phone.png, saved.png, and the report's zip into <dir>.
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';
import { resolve } from 'node:path';

const BASE = process.env.BASE ?? 'http://localhost:4300';
const [dir, attemptId] = process.argv.slice(2);
if (!dir || !attemptId) throw new Error('usage: node report.mjs <dir> <attemptId>');
mkdirSync(dir, { recursive: true });

const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true, args: ['--hide-scrollbars', '--force-color-profile=srgb', '--mute-audio'] });
const errors = [];
async function open(width, height) {
  const context = await browser.createBrowserContext();
  const page = await context.newPage();
  await page.setViewport({ width, height });
  page.on('console', (m) => m.type() === 'error' && errors.push(m.text()));
  const session = await browser.target().createCDPSession();
  await session.send('Browser.setDownloadBehavior', { behavior: 'allow', downloadPath: resolve(dir), browserContextId: context.id });
  await page.goto(`${BASE}/attempts/${attemptId}`);
  await page.waitForSelector('main > :not(router-outlet)');
  await page.evaluate(() => document.fonts.ready);
  await page.locator('app-report-problem button.open').click();
  await page.waitForSelector('app-report-problem dialog[open]');
  // The recording on the page is chosen once the list has come.
  await page.waitForFunction((id) => document.querySelector('#report-recording').value === id, {}, attemptId);
  return page;
}

const phone = await open(390, 844);
await phone.screenshot({ path: `${dir}/dialog-phone.png` });

const page = await open(1280, 900);
await page.type('#report-description', 'The last step was called before the one before it was done.');
await page.screenshot({ path: `${dir}/dialog.png` });
await page.locator('app-report-problem button[type=submit]').click();
await page.waitForSelector('app-report-problem .done');
await page.screenshot({ path: `${dir}/saved.png` });
console.log(await page.$eval('app-report-problem .done', (e) => e.textContent.trim().replace(/\s+/g, ' ')));
// The download is written a moment after the page says so.
await new Promise((r) => setTimeout(r, 1000));
if (errors.length) console.log('console errors:', errors);
await browser.close();
