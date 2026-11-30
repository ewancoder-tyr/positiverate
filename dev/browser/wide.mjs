// node wide.mjs <path>...: at phone width, names what sticks out past the right edge.
import puppeteer from 'puppeteer-core';
import { pretendStudent } from './student.mjs';
const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true });
for (const path of process.argv.slice(2)) {
  const page = await browser.newPage();
  await page.setViewport({ width: 420, height: 880 });
  await pretendStudent(page, { preferences: { welcomed: true, lockLessons: false } });
  await page.goto((process.env.BASE ?? 'http://localhost:4300') + path, { waitUntil: 'domcontentloaded' });
  await page.waitForSelector('main > :not(router-outlet)'); await new Promise((r) => setTimeout(r, 2500));
  const out = await page.evaluate(() => {
    const w = document.documentElement.clientWidth, found = [];
    for (const e of document.querySelectorAll('main *')) {
      const r = e.getBoundingClientRect();
      if (r.right > w + 1) {
        let clipped = false;
        for (let p = e.parentElement; p && p !== document.body; p = p.parentElement) { const o = getComputedStyle(p).overflowX; if (o !== 'visible') { clipped = true; break; } }
        if (!clipped) found.push(`${e.tagName.toLowerCase()}.${String(e.className?.baseVal ?? e.className).replace(/ /g, '.')} right=${r.right.toFixed(0)} width=${r.width.toFixed(0)}`);
      }
    }
    return { scroll: document.documentElement.scrollWidth - w, found: found.slice(0, 12) };
  });
  console.log(path, JSON.stringify(out, null, 1));
  await page.close();
}
await browser.close();
