// Runs the app for whoever writes the checklists: the same app as `npm start`, reachable from a phone on the
// network, with "Save as default" in the editor. That button sends the edited checklist here, and it is written
// into library/ as the checklist everyone gets with the next deployment. The deployed app is built without the
// button and has no such server.
//   npm run author
// Anyone who can reach this machine's port 4310 can then rewrite the checklists in library/: run it on a
// network you trust.
import { spawn } from 'node:child_process';
import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { createServer } from 'node:http';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import prettier from 'prettier';

const ROOT = join(dirname(fileURLToPath(import.meta.url)), '..');
// The app's dev server passes /author on to this port (dev/author-proxy.json).
const PORT = 4314;
const ID = /^[a-z0-9]+(-[a-z0-9]+)*$/;
const LIMIT = 2_000_000;

/** Writes one checklist of the library. Returns what is wrong with the request, or null. */
async function save(aircraft, checklist, body) {
  if (!ID.test(aircraft) || !ID.test(checklist)) return 'Unable: no such checklist.';
  const folder = join(ROOT, 'library', aircraft);
  const listed = existsSync(join(folder, 'aircraft.json'))
    ? JSON.parse(readFileSync(join(folder, 'aircraft.json'), 'utf8')).checklists
    : [];
  // A new checklist also needs its line in aircraft.json and its import in src/app/library.ts.
  if (!listed.includes(checklist)) return `Unable: ${aircraft} has no checklist "${checklist}".`;

  let content;
  try {
    content = JSON.parse(body);
  } catch {
    return 'Unable: not JSON.';
  }
  if (content?.id !== checklist || !Array.isArray(content.groups)) return 'Unable: not this checklist.';

  const file = join(folder, `${checklist}.json`);
  const options = await prettier.resolveConfig(file);
  // Prettier keeps an object on several lines when it is given so: the file stays one key a line, as written by hand.
  writeFileSync(file, await prettier.format(JSON.stringify(content, null, 2), { ...options, filepath: file }));
  console.log(`Saved library/${aircraft}/${checklist}.json`);
  return null;
}

const server = createServer((request, response) => {
  const [, root, aircraft, checklist, more] = new URL(request.url, 'http://localhost').pathname.split('/');
  if (request.method !== 'PUT' || root !== 'author' || !checklist || more !== undefined) {
    response.writeHead(404).end('Unable: no such address.');
    return;
  }
  let body = '';
  request.setEncoding('utf8');
  request.on('data', (chunk) => {
    body += chunk;
    if (body.length > LIMIT) request.destroy();
  });
  request.on('end', async () => {
    const failure = await save(aircraft, checklist, body).catch((error) => `Unable: ${error.message}`);
    response.writeHead(failure ? 400 : 204, { 'Content-Type': 'text/plain; charset=utf-8' }).end(failure ?? undefined);
  });
});
server.listen(PORT, '127.0.0.1');

const app = spawn(join(ROOT, 'node_modules', '.bin', 'ng'), ['serve', '--configuration', 'author'], {
  cwd: ROOT,
  stdio: 'inherit',
});
app.on('exit', (code) => process.exit(code ?? 0));
for (const signal of ['SIGINT', 'SIGTERM']) process.on(signal, () => app.kill(signal));
