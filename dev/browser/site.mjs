// Looks at the public website: every page at desktop and phone width, with what went wrong listed.
// Build the site and serve it with its own host first:
//   (in web/) npm run build:site
//   dotnet run --project src/PositiveRate.Site        (http://localhost:4310)
// node site.mjs <outDir>     (BASE=http://localhost:4310)
// It checks: no console error, no failed request, no page scrolling sideways, every link between pages answers,
// an unknown address answers 404 with the missing page, and each page's text is in the HTML the host sends
// (so it reads without JavaScript), with its title, description, and robots line.
import puppeteer from 'puppeteer-core';
import { mkdirSync, writeFileSync } from 'node:fs';

const BASE = process.env.BASE ?? 'http://localhost:4310';
const out = process.argv[2];
mkdirSync(out, { recursive: true });

const PAGES = ['/', '/features/', '/course/', '/docs/', '/limits/', '/download/', '/creators/', '/no-such-page'];
const VIEWPORTS = { desktop: { width: 1400, height: 900 }, phone: { width: 390, height: 844 } };
const problems = [];
const notes = [];

// Without a browser: what the host sends is the page.
const links = new Set();
for (const path of PAGES) {
  const response = await fetch(BASE + path);
  const html = await response.text();
  const missing = path === '/no-such-page';
  if (response.status !== (missing ? 404 : 200)) problems.push(`${path}: status ${response.status}`);
  const text = html.replace(/<script[\s\S]*?<\/script>|<style[\s\S]*?<\/style>/g, '').replace(/<[^>]+>/g, ' ').replace(/\s+/g, ' ');
  const title = /<title>([^<]*)<\/title>/.exec(html)?.[1];
  const description = /<meta name="description" content="([^"]*)"/.exec(html)?.[1];
  const robots = /<meta name="robots" content="([^"]*)"/.exec(html)?.[1];
  const canonical = /<link rel="canonical" href="([^"]*)"/.exec(html)?.[1];
  notes.push(`${path}: ${text.length} characters of text | title "${title}" | robots "${robots}" | canonical ${canonical ?? 'none'} | description ${description?.length ?? 0} characters`);
  if (text.length < 400) problems.push(`${path}: the HTML holds almost no text (${text.length} characters)`);
  if (!/<h1/.test(html)) problems.push(`${path}: no heading in the HTML`);
  if (!title || !description || !robots) problems.push(`${path}: title, description, or robots is missing`);
  for (const [, href] of html.matchAll(/href="([^"#]+)(?:#[^"]*)?"/g)) if (href.startsWith('/') || !/^[a-z]+:/.test(href)) links.add(new URL(href, BASE + '/').pathname);
  for (const [, src] of html.matchAll(/<img[^>]+src="([^"]+)"/g)) links.add(new URL(src, BASE + '/').pathname);
}
for (const path of [...links, '/robots.txt', '/sitemap.xml', '/favicon.ico', '/api/health']) {
  const response = await fetch(BASE + path);
  if (!response.ok) problems.push(`link ${path}: status ${response.status}`);
}
notes.push(`${links.size} links and pictures asked for`);

const browser = await puppeteer.launch({ executablePath: process.env.CHROMIUM ?? '/usr/bin/chromium', headless: true, args: ['--hide-scrollbars', '--force-color-profile=srgb'] });
for (const [vname, viewport] of Object.entries(VIEWPORTS)) {
  for (const path of PAGES) {
    const name = `${vname}-${path.replaceAll('/', '') || 'home'}`;
    const context = await browser.createBrowserContext();
    const page = await context.newPage();
    await page.setViewport(viewport);
    page.on('console', (m) => { if (m.type() === 'error' && !(path === '/no-such-page' && /404/.test(m.text()))) problems.push(`${name}: console: ${m.text()}`); });
    page.on('pageerror', (e) => problems.push(`${name}: error: ${e.message}`));
    page.on('response', (r) => { if (r.status() >= 400 && r.url() !== BASE + '/no-such-page') problems.push(`${name}: ${r.status()} ${r.url()}`); });
    await page.goto(BASE + path, { waitUntil: 'networkidle0' });
    await page.evaluate(() => document.fonts.ready);
    // Pictures further down arrive when scrolled to: go down the page once so the whole of it is drawn.
    await page.evaluate(async () => {
      for (let y = 0; y < document.documentElement.scrollHeight; y += 600) { window.scrollTo(0, y); await new Promise((r) => setTimeout(r, 60)); }
      window.scrollTo(0, 0);
    });
    await new Promise((r) => setTimeout(r, 500));
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - document.documentElement.clientWidth);
    if (overflow > 1) problems.push(`${name}: page scrolls sideways by ${overflow}px`);
    await page.screenshot({ path: `${out}/${name}.png`, fullPage: true });
    await context.close();
  }
}

// Moving between pages inside the browser: press every link of the header from the front page.
{
  const page = await browser.newPage();
  await page.setViewport(VIEWPORTS.desktop);
  await page.goto(BASE + '/', { waitUntil: 'networkidle0' });
  const labels = await page.$$eval('header nav a', (all) => all.map((a) => a.textContent.trim()));
  for (const label of labels) {
    await page.evaluate((text) => [...document.querySelectorAll('header nav a')].find((a) => a.textContent.trim() === text).click(), label);
    await new Promise((r) => setTimeout(r, 300));
    const heading = await page.$eval('main h1', (h) => h.textContent.trim());
    notes.push(`pressed "${label}": ${new URL(page.url()).pathname}, heading "${heading}", title "${await page.title()}"`);
  }
  await page.close();
}
await browser.close();

writeFileSync(`${out}/problems.txt`, problems.join('\n') + '\n');
console.log(notes.join('\n'));
console.log(problems.length ? `\n${problems.length} problems:\n${problems.join('\n')}` : '\nno problems');
