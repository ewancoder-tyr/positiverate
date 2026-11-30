// The overlay held by its own tab: floats it there, then checks the lesson tab knows and survives a reload of the lesson tab.
// node overlay.mjs <outDir> [exerciseId]
import puppeteer from 'puppeteer-core';
import { mkdirSync } from 'node:fs';
import { pretendStudent } from './student.mjs';

const BASE = process.env.BASE ?? 'http://localhost:4300';
const out = process.argv[2];
const exerciseId = process.argv[3] ?? 'straight-level';
mkdirSync(out, { recursive: true });

const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true, args: ['--hide-scrollbars', '--force-color-profile=srgb', '--mute-audio', '--autoplay-policy=no-user-gesture-required'] });
const ready = (page) => page.waitForSelector('main > :not(router-outlet)').then(() => page.evaluate(() => document.fonts.ready.then(() => true)));
const open = async (path) => {
  const page = await browser.newPage();
  await page.setViewport({ width: 1100, height: 900 });
  page.on('console', (m) => m.type() === 'error' && console.log('console error:', m.text()));
  await pretendStudent(page, { done: [], preferences: { lockLessons: false, welcomed: true } });
  await page.goto(BASE + path);
  await ready(page);
  return page;
};
const note = (page) => page.waitForSelector('.recorder .also', { timeout: 8000 }).then(() => page.$eval('.recorder .also', (e) => e.innerText.replace(/\s+/g, ' ').trim()));

const lesson = await open(`/exercises/${exerciseId}`);
console.log('lesson, before:', await note(lesson));
await (await lesson.$('.recorder')).screenshot({ path: `${out}/lesson-before.png` });

const holder = await open(`/overlay/${exerciseId}`);
await holder.screenshot({ path: `${out}/holder-before.png` });
await holder.bringToFront();
await holder.evaluate(() => [...document.querySelectorAll('button')].find((b) => b.innerText === 'Float the overlay').click());
await holder.waitForFunction(() => document.querySelector('h1').innerText.startsWith('The overlay is on'));
await new Promise((r) => setTimeout(r, 500));
console.log('holder floating:', await holder.evaluate(() => !!document.pictureInPictureElement), '| title:', await holder.title());
await holder.screenshot({ path: `${out}/holder-on.png` });

console.log('lesson, overlay held:', await note(lesson));
await lesson.reload();
await ready(lesson);
await new Promise((r) => setTimeout(r, 300));
console.log('lesson, after its reload:', await note(lesson));
console.log('holder still floating:', await holder.evaluate(() => !!document.pictureInPictureElement));
await lesson.bringToFront();
await lesson.screenshot({ path: `${out}/lesson-held.png` });
console.log('holder floating with the lesson in front:', await holder.evaluate(() => !!document.pictureInPictureElement));

await holder.evaluate(() => [...document.querySelectorAll('button')].find((b) => b.innerText === 'Close the overlay').click());
await new Promise((r) => setTimeout(r, 300));
console.log('lesson, overlay closed:', await note(lesson));
await browser.close();
