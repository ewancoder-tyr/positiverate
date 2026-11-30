// The Cessna 172 checklists are edited in C172 PPL: First Solo and carried, unchanged, by the other courses that use them.
//   node dev/courses/sync-checklists.mjs           copy First Solo's checklists into those courses
//   node dev/courses/sync-checklists.mjs --check   change nothing, only say which copies differ
// A course is a whole package, so each has its own file: this keeps the files alike. OurCourseTests fails when one is forgotten.
import { copyFileSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const COURSES = join(dirname(fileURLToPath(import.meta.url)), '..', '..', 'courses');
const FROM = 'positive-rate-ppl';
const INTO = ['positive-rate-ppl-navigation'];

const file = (course) => join(COURSES, course, 'checklists.json');
const check = process.argv.includes('--check');
const differing = INTO.filter((course) => !readFileSync(file(course)).equals(readFileSync(file(FROM))));

if (differing.length === 0) console.log('The checklists are alike.');
for (const course of differing) {
  if (!check) copyFileSync(file(FROM), file(course));
  console.log(`${course}: ${check ? 'differs from' : 'copied from'} ${FROM}`);
}
if (check && differing.length > 0) process.exitCode = 1;
