// Takes one published course out of a catalog: `node packaging/course-from-catalog.mjs <catalog address> <course folder> <to folder>`.
//
// The course folder is the checkout's (courses/<id>): its manifest says which id and version are wanted. The archive
// of exactly that version is downloaded, checked against the catalog's size and checksum, and unpacked into
// <to folder>/<id>, as a download of the school carries the course: without the fallback audio, which a download
// has in its own pack.
//
// For a release built where the recorded voices are not on disk (packaging/build-release.sh with
// COURSES_FROM_CATALOG): the catalog is where they are published. It stops when the catalog does not list the
// version, so a release never ships a course that was not published first.
import { createHash } from 'node:crypto';
import { execFileSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { join, resolve } from 'node:path';

const [address, courseFolder, to] = process.argv.slice(2);
if (!address || !courseFolder || !to) {
  console.error('Usage: node packaging/course-from-catalog.mjs <catalog address> <course folder> <to folder>');
  process.exit(2);
}

const stop = (why) => {
  console.error(why);
  process.exit(1);
};

/** A connection that fails or a server's own error (5xx) is tried again: one bad minute must not fail a release. */
async function fetched(url) {
  for (let attempt = 1; ; attempt++) {
    const last = attempt === 4;
    try {
      const response = await fetch(url, { cache: 'no-store' });
      if (response.ok) return Buffer.from(await response.arrayBuffer());
      if (response.status < 500 || last) stop(`${url} answers ${response.status}.`);
    } catch (error) {
      if (last) stop(`${url} cannot be reached: ${error.message}`);
    }
    await new Promise((done) => setTimeout(done, 5000));
  }
}

const catalog = address.endsWith('/') ? address : `${address}/`;
const { id, version } = JSON.parse(readFileSync(join(resolve(courseFolder), 'manifest.json'), 'utf8'));
const index = JSON.parse((await fetched(new URL('index.json', catalog))).toString('utf8'));
const entry = index.courses.find((course) => course.id === id && course.version === version);
if (!entry) stop(`The catalog at ${catalog} does not list ${id} version ${version}. Publish the course first (docs/releasing.md).`);

const archive = await fetched(new URL(entry.url, catalog));
const sha256 = createHash('sha256').update(archive).digest('hex');
if (archive.length !== entry.size || sha256 !== entry.sha256) stop(`${entry.url} is not the file the catalog lists: its size or checksum differs.`);

const target = resolve(to);
mkdirSync(target, { recursive: true });
const work = mkdtempSync(join(target, '.from-catalog-'));
try {
  writeFileSync(join(work, 'course.zip'), archive);
  execFileSync('python3', ['-I', '-m', 'zipfile', '-e', join(work, 'course.zip'), join(work, 'unpacked')]);
  const course = join(work, 'unpacked', id);
  if (!existsSync(join(course, 'manifest.json'))) stop(`${entry.url} does not hold the folder ${id}.`);
  rmSync(join(course, 'voice-fallback'), { recursive: true, force: true });
  rmSync(join(target, id), { recursive: true, force: true });
  renameSync(course, join(target, id));
} finally {
  rmSync(work, { recursive: true, force: true });
}
console.log(`${id} version ${version} is in ${join(target, id)}, as the catalog at ${catalog} holds it.`);
