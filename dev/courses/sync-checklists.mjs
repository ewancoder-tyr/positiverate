// The Cessna 172 checklists are written in the checklists app (checklists/library, edited there with `npm run author`)
// and carried by the courses that use them, in the app's own format.
//   node dev/courses/sync-checklists.mjs           write the app's checklists into those courses
//   node dev/courses/sync-checklists.mjs --check   change nothing, only say which courses differ
// A course is a whole package, so each has its own file: this keeps the files true to the library. OurCourseTests
// fails when one is forgotten. A course keeps its own title and lede; the variants and the checklists are the app's.
import { readFileSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const AIRCRAFT = join(ROOT, 'checklists', 'library', 'c172s');
const COURSES = {
  'courses/positive-rate-ppl': ['quick', 'full'],
  'courses/positive-rate-ppl-navigation': ['quick', 'full'],
  'courses/positive-rate-ifr': ['quick', 'full'],
  'courses/positive-rate-ppl-extreme': ['procedures'],
  'drafts/positive-rate-ppl-advanced': ['quick', 'full'],
};

const read = (file) => JSON.parse(readFileSync(file, 'utf8'));
const check = process.argv.includes('--check');
const { variants } = read(join(AIRCRAFT, 'aircraft.json'));

let differing = 0;
for (const [course, ids] of Object.entries(COURSES)) {
  const file = join(ROOT, course, 'checklists.json');
  const before = readFileSync(file, 'utf8');
  const { title, lede } = JSON.parse(before);
  const checklists = ids.map((id) => read(join(AIRCRAFT, `${id}.json`)));
  // A course names the variants only when a line of its checklists reads differently on one.
  const used = checklists.some((one) => one.groups.some((group) => group.lists.some((list) => list.items.some((item) => item.variants))));
  const after = JSON.stringify({ title, lede, ...(used ? { variants } : {}), checklists }, null, 2) + '\n';
  if (after === before) continue;

  differing++;
  if (!check) writeFileSync(file, after);
  console.log(`${course}: ${check ? 'differs from' : 'written from'} the checklists app's library`);
}
if (differing === 0) console.log('The courses carry the library’s checklists.');
if (check && differing > 0) process.exitCode = 1;
