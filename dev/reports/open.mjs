// Opens a problem report as a temporary school: the recording as the student had it, with their course files.
//   node dev/reports/open.mjs <report.zip> [port]
// Unpacks into dev/reports/opened/<name>/ (ignored by git), prints what the report says, and, when it holds a recording,
// runs a school on that folder until Ctrl+C. A report comes from a stranger: it is only ever read as data, never run.
import { execFileSync, spawn } from 'node:child_process';
import { existsSync, mkdirSync, readFileSync, rmSync } from 'node:fs';
import { basename, dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const [zip, port = '4390'] = process.argv.slice(2);
if (!zip) {
  console.error('usage: node dev/reports/open.mjs <report.zip> [port]');
  process.exit(1);
}

const checkout = resolve(dirname(fileURLToPath(import.meta.url)), '../..');
const folder = join(checkout, 'dev/reports/opened', basename(zip, '.zip'));
rmSync(folder, { recursive: true, force: true });
mkdirSync(folder, { recursive: true });
// unzip refuses an entry that would land outside the folder.
execFileSync('unzip', ['-q', resolve(zip), '-d', folder]);

const about = JSON.parse(readFileSync(join(folder, 'report.json'), 'utf8'));
const { description, courses, strictness, ...facts } = about;
console.log(facts);
console.log('courses:', courses.map((c) => `${c.id} v${c.version}`).join(', '));
console.log('strictness:', strictness.active, strictness.hardcore ? '(hardcore)' : '');
console.log(`\n${description}\n`);
console.log(`Unpacked into ${folder}`);

if (!existsSync(join(folder, 'school.db'))) process.exit(0);

const reported = join(folder, 'courses');
const args = [
  'run', '--project', join(checkout, 'src/PositiveRate.Host'), '--',
  `--Urls=http://localhost:${port}`, `--Storage:DataDir=${folder}`, `--Courses:Dir=${existsSync(reported) ? reported : join(checkout, 'courses')}`,
  '--Connector:Enabled=false', '--Host:OpenBrowser=false',
];
console.log(`\nThe recording: http://localhost:${port}/attempts/${about.recordingId}`);
console.log(`To grade it with the checkout's course instead, copy that course over ${reported}, restart this, and POST /api/attempts/${about.recordingId}/regrade\n`);
spawn('dotnet', args, { stdio: 'inherit' }).on('exit', (code) => process.exit(code ?? 0));
