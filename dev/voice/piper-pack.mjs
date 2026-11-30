// Makes the fallback voice pack: every line the instructor can say, spoken by Piper.
// A release ships this pack and no Piper, so it must be complete: the script ends with an error when a line has no audio.
//   node piper-pack.mjs <pack folder>          make what is missing, remove audio of lines no longer spoken
//   node piper-pack.mjs <pack folder> --check  change nothing, only say what is missing
// The lines come from a running school (BASE, default http://localhost:4300), so they are exactly the ones it will ask
// for. Piper and its voice are PIPER and PIPER_VOICE (default: tools/piper, as the checkout's own school uses them).
// Needs lame. Piper costs nothing, so this runs with every release build; a changed voice file makes every line again.
import { spawn } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { availableParallelism } from 'node:os';
import { basename, dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

const REPO = join(dirname(fileURLToPath(import.meta.url)), '..', '..');
const BASE = process.env.BASE ?? 'http://localhost:4300';
const PIPER = resolve(process.env.PIPER ?? join(REPO, 'tools/piper/piper/piper'));
const VOICE = resolve(process.env.PIPER_VOICE ?? join(REPO, 'tools/piper/voice.onnx'));
const BITRATE = '48';

const args = process.argv.slice(2);
const check = args.includes('--check');
const PACK = resolve(args.find((arg) => !arg.startsWith('--')) ?? '');
if (!args.some((arg) => !arg.startsWith('--'))) throw new Error('Usage: node piper-pack.mjs <pack folder> [--check]');
const MANIFEST = join(PACK, 'pack.json');

/** The same name the server looks for: LineAudio.FileName. */
const fileName = (text) => createHash('sha256').update(text, 'utf8').digest('hex').toUpperCase().slice(0, 32);

async function ask(path) {
  const response = await fetch(`${BASE}/api/speech/${path}`);
  if (!response.ok) throw new Error(`The school at ${BASE} answered ${response.status}: is it running?`);
  return response.json();
}

function run(command, commandArgs, input) {
  return new Promise((done, fail) => {
    const child = spawn(command, commandArgs, { stdio: [input === undefined ? 'ignore' : 'pipe', 'ignore', 'pipe'] });
    let errors = '';
    child.stderr.on('data', (chunk) => { errors = (errors + chunk).slice(-2000); });
    child.on('error', (error) => fail(new Error(`${command} could not be started: ${error.message}`)));
    child.on('close', (code) => (code === 0 ? done() : fail(new Error(`${basename(command)} ended with ${code}:\n${errors}`))));
    if (input !== undefined) child.stdin.end(input);
  });
}

/** Everything the school can ask the audio of. */
const lines = new Map();
for (const text of await ask('lines')) lines.set(fileName(text), text);

const voice = { name: JSON.parse(readFileSync(`${VOICE}.json`, 'utf8')).dataset ?? basename(VOICE), sha256: createHash('sha256').update(readFileSync(VOICE)).digest('hex') };
const old = existsSync(MANIFEST) ? JSON.parse(readFileSync(MANIFEST, 'utf8')) : {};
const sameVoice = old.voice?.sha256 === voice.sha256;
const audio = existsSync(PACK) ? readdirSync(PACK).filter((file) => file.endsWith('.mp3')).map((file) => file.slice(0, -4)) : [];
const stale = audio.filter((name) => !sameVoice || !lines.has(name));
const missing = [...lines].filter(([name]) => !sameVoice || !audio.includes(name));

console.log(`${lines.size} lines are spoken. Piper voice: ${voice.name}. To make: ${missing.length}. To remove: ${stale.length}.`);
if (check) process.exit(missing.length ? 1 : 0);

mkdirSync(PACK, { recursive: true });
for (const name of stale) rmSync(join(PACK, `${name}.mp3`));

if (missing.length) {
  // One Piper for all the lines: starting it for each would load the voice each time.
  const wav = (name) => join(PACK, `${name}.wav`);
  await run(PIPER, ['--model', VOICE, '--json-input'], missing.map(([name, text]) => JSON.stringify({ text, output_file: wav(name) })).join('\n') + '\n');
  const queue = [...missing];
  await Promise.all(Array.from({ length: availableParallelism() }, async () => {
    for (let next = queue.shift(); next; next = queue.shift()) {
      const [name] = next;
      if (!existsSync(wav(name))) throw new Error(`Piper made no audio for: ${next[1]}`);
      await run('lame', ['--quiet', '-m', 'm', '-b', BITRATE, wav(name), join(PACK, `${name}.mp3`)]);
      rmSync(wav(name));
    }
  }));
}

const sorted = Object.fromEntries([...lines].sort(([a], [b]) => a.localeCompare(b)));
writeFileSync(MANIFEST, JSON.stringify({ label: 'Piper', voice, lines: sorted }, null, 2) + '\n');

const without = [...lines.keys()].filter((name) => !existsSync(join(PACK, `${name}.mp3`)));
if (without.length) throw new Error(`${without.length} lines have no audio, such as: ${lines.get(without[0])}`);
console.log(`The pack in ${PACK} has all ${lines.size} lines.`);
