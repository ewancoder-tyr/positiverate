// Lists a release's downloads: `node packaging/release-list.mjs <version> <release folder>`.
// Called last by packaging/build-release.sh. Writes two files into the release folder, both published with the
// downloads: SHA256SUMS, and release.json, which the website's Download page is made from (site/release-page.mjs).
import { createHash } from 'node:crypto';
import { createReadStream, existsSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const [version, given] = process.argv.slice(2);
if (!version || !given) {
  console.error('Usage: node packaging/release-list.mjs <version> <release folder>');
  process.exit(2);
}
const folder = resolve(given);
const root = resolve(dirname(fileURLToPath(import.meta.url)), '..');

/** "0.1.0-beta" is said "Beta 0.1"; a version with no stage is said as it is. A last ".0" is not said. */
function spoken(v) {
  const [number, stage] = v.split('-');
  const short = number.replace(/\.0$/, '');
  return stage ? `${stage[0].toUpperCase()}${stage.slice(1)} ${short}` : short;
}

/** The courses the larger download comes with, by their titles (packaging/SHIPPED-COURSES names them by id). */
const shipped = readFileSync(join(root, 'packaging/SHIPPED-COURSES'), 'utf8').split(/\s+/).filter(Boolean)
  .map((id) => JSON.parse(readFileSync(join(root, 'courses', id, 'manifest.json'), 'utf8')).title);

/** Each download, in the order the page offers them: with the courses first, then the school alone. */
const systems = [
  { system: 'linux', label: 'Linux', kind: 'AppImage', rid: 'linux-x64', ending: 'AppImage' },
  { system: 'linux', label: 'Linux', kind: 'Folder (tar.gz)', rid: 'linux-x64', ending: 'tar.gz' },
  { system: 'windows', label: 'Windows', kind: 'Folder (zip)', rid: 'win-x64', ending: 'zip' },
  { system: 'macos', label: 'macOS, Apple silicon', kind: 'Folder (tar.gz)', rid: 'osx-arm64', ending: 'tar.gz' },
  { system: 'macos', label: 'macOS, Intel', kind: 'Folder (tar.gz)', rid: 'osx-x64', ending: 'tar.gz' },
];
const offered = [
  ...(shipped.length ? systems.map(({ rid, ending, ...shown }) => ({ ...shown, courses: shipped, file: `positiverate-${version}-${rid}-with-course.${ending}` })) : []),
  ...systems.map(({ rid, ending, ...shown }) => ({ ...shown, courses: [], file: `positiverate-${version}-${rid}.${ending}` })),
];
const sources = `positiverate-${version}-gpl-sources.tar.gz`;

const sha256 = (file) =>
  new Promise((done, fail) => {
    const hash = createHash('sha256');
    createReadStream(file).on('data', (chunk) => hash.update(chunk)).on('end', () => done(hash.digest('hex'))).on('error', fail);
  });

async function described(entry) {
  const path = join(folder, entry.file);
  if (!existsSync(path)) {
    console.error(`${entry.file} is not in ${folder}.`);
    process.exit(1);
  }
  return { ...entry, size: statSync(path).size, sha256: await sha256(path) };
}

const downloads = [];
for (const entry of offered) downloads.push(await described(entry));
const source = await described({ file: sources });

writeFileSync(join(folder, 'SHA256SUMS'), [...downloads, source].map((d) => `${d.sha256}  ${d.file}\n`).join(''));

/** The day the changelog gives the release, so a build on another day or in another time zone says the same. */
function released(name) {
  const heading = new RegExp(`^## ${name.replaceAll('.', '\\.')} \\((\\d{4}-\\d{2}-\\d{2})\\)$`, 'm');
  return readFileSync(join(root, 'CHANGELOG.md'), 'utf8').match(heading)?.[1] ?? new Date().toLocaleDateString('sv-SE');
}

const name = spoken(version);
const release = { version, name, date: released(name), downloads, sources: source };
writeFileSync(join(folder, 'release.json'), JSON.stringify(release, null, 2) + '\n');
console.log(`Listed ${name} (${version}) in ${join(folder, 'release.json')}.`);
