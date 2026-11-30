// Fetches the problem reports schools have sent to the public website: `node site/reports-down.mjs [--keep]`.
//
// Every finished report in the site's reports folder on the server (compose.yml mounts it) is copied into
// dev/reports/inbox/ of this checkout (ignored by git), and then removed from the server, which frees the
// inbox's room for new ones. With --keep nothing is removed there. A report still arriving is left alone.
// Open one with `node dev/reports/open.mjs dev/reports/inbox/<name>.zip`.
//
// The reports belong to the user the site runs as, so the account that fetches must be allowed to read and
// remove them. The server is an ssh alias, `tyrmain` unless DEPLOY_HOST says otherwise, and the folder is
// /data/tyr/prod/positiverate/data/reports unless REPORTS_DIR says otherwise.
import { execFileSync, spawnSync } from 'node:child_process';
import { mkdirSync } from 'node:fs';
import { dirname, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const host = process.env.DEPLOY_HOST ?? 'tyrmain';
const reports = process.env.REPORTS_DIR ?? '/data/tyr/prod/positiverate/data/reports';
const keep = process.argv.includes('--keep');
const inbox = resolve(dirname(fileURLToPath(import.meta.url)), '../dev/reports/inbox');

/** Wraps text in single quotes for a shell, so that it arrives as one argument. */
const quote = (text) => `'${text.replaceAll("'", "'\\''")}'`;
const inFolder = (command) => `cd ${quote(reports)} && ${command}`;

// The names are made by the site (a time and eight hex digits), and only such names are asked for or removed.
const listed = execFileSync('ssh', [host, inFolder('ls -1')], { encoding: 'utf8' });
const names = listed.split('\n').filter((name) => /^[0-9]{8}-[0-9]{6}-[0-9a-f]{8}\.zip$/.test(name));
if (names.length === 0) {
  console.log('No reports are waiting.');
  process.exit(0);
}

mkdirSync(inbox, { recursive: true });
const fetched = spawnSync('sh', ['-c', `ssh ${host} ${quote(inFolder(`tar cf - ${names.join(' ')}`))} | tar xf - -C ${quote(inbox)}`], { stdio: 'inherit' });
if (fetched.status !== 0) {
  console.error('\nThe reports were not fetched. Nothing was removed on the server.');
  process.exit(fetched.status ?? 1);
}

if (!keep) execFileSync('ssh', [host, inFolder(`rm -f ${names.join(' ')}`)], { stdio: 'inherit' });
console.log(`${names.length} ${names.length === 1 ? 'report' : 'reports'} in ${inbox}${keep ? ', kept on the server too' : ''}:`);
for (const name of names) console.log(`  ${name}`);
