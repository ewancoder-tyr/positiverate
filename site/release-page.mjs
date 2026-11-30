// Gives the website's Download page the release it offers: `node site/release-page.mjs <release.json>`.
//
// release.json is written by the release build (packaging/release-list.mjs) and published with the downloads.
// This writes it into web/projects/site/src/app/release.ts, which a checkout keeps empty: the pipeline runs it
// before it builds the site's image, and the change is never committed.
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const [given] = process.argv.slice(2);
if (!given) {
  console.error('Usage: node site/release-page.mjs <release.json>');
  process.exit(2);
}

const release = JSON.parse(readFileSync(resolve(given), 'utf8'));
for (const key of ['version', 'name', 'date', 'downloads', 'sources']) {
  if (!(key in release)) {
    console.error(`${given} is not a release list: it has no "${key}".`);
    process.exit(1);
  }
}

const page = resolve(dirname(fileURLToPath(import.meta.url)), '../web/projects/site/src/app/release.ts');
writeFileSync(
  page,
  `// Written by site/release-page.mjs for one build of the site. Do not commit.\n` +
    `import { Release } from './release-types';\n\n` +
    `export const RELEASE: Release | null = ${JSON.stringify(release, null, 2)};\n`,
);
console.log(`The Download page offers ${release.name} (${release.version}).`);
