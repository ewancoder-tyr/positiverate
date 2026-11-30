// Records the instructor's lines with ElevenLabs into the courses: every course carries its voices itself,
// courses/<course>/voice/<id>/, and holds every recorded line it says, the lines the school says in every course (verdicts,
// scores, cues) included. A line two courses say is recorded once and copied into the other, never paid for twice.
// Which voices there are is said in voice/<id>/pack.json at the repo root (us, uk): the school plays nothing from there.
//   node generate.mjs              record every line that has no audio yet, remove audio of lines no longer spoken
//   node generate.mjs --dry        only say what would be done and how many characters it would cost
//   node generate.mjs --limit 5    record at most five lines per voice and place
//   node generate.mjs --only uk    one voice only
//   node generate.mjs --course positive-rate-ppl
//                                  that course's lines only
//   node generate.mjs --exercises familiarization,controls
//                                  only these exercises' lines, with the ones no exercise says (opening states, and what the school says in every course)
// The lines come from the running school (BASE, default http://localhost:4300), so they are exactly the ones it will ask for,
// and so does each course's folder. A voice is chosen in voice/<id>/pack.json:
//   {"label": "American", "voice": {"id": "<ElevenLabs voice id>", "name": "Brian", "model": "eleven_multilingual_v2"}}
// Changing the voice there records all of its lines again, in every place. A course's voice folder gets its own pack.json
// (the label, and what was recorded with which voice) when its first line is recorded.
import { createHash } from 'node:crypto';
import { copyFileSync, existsSync, mkdirSync, readdirSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import { speak } from './elevenlabs.mjs';

const BASE = process.env.BASE ?? 'http://localhost:4300';
const ROOT = resolve(process.env.PACK ?? join(dirname(fileURLToPath(import.meta.url)), '..', '..', 'voice'));
const FORMAT = 'mp3_44100_64';
const AT_ONCE = 3;

const args = process.argv.slice(2);
const value = (name) => (args.includes(name) ? args[args.indexOf(name) + 1] : null);
const dry = args.includes('--dry');
const limit = args.includes('--limit') ? Number(value('--limit')) : Infinity;
const only = value('--only');
const onlyCourse = value('--course');
const exercises = value('--exercises')?.split(',') ?? null;

const ask = async (path) => {
  const response = await fetch(BASE + path);
  if (!response.ok) throw new Error(`The school at ${BASE} answered ${response.status} to ${path}: is it running, and built with this change?`);
  return response.json();
};

/** Every "say" in a piece of the syllabus. */
function said(part, found = new Set()) {
  if (Array.isArray(part)) part.forEach((item) => said(item, found));
  else if (part && typeof part === 'object') {
    for (const [key, text] of Object.entries(part)) {
      if (key === 'say' && typeof text === 'string') found.add(text);
      else said(text, found);
    }
  }
  return found;
}

const courses = (await ask('/api/courses')).courses.map((c) => c.manifest.id);
if (onlyCourse && !courses.includes(onlyCourse)) throw new Error(`No such course: ${onlyCourse}. There is: ${courses.join(', ')}.`);
if (exercises) {
  const all = (await Promise.all(courses.map(async (id) => (await ask(`/api/courses/${id}/syllabus`)).exercises))).flat();
  const unknown = exercises.filter((id) => !all.some((e) => e.exerciseId === id));
  if (unknown.length) throw new Error(`No such exercise: ${unknown.join(', ')}`);
}

/**
 * The places audio is recorded into, one a course, each with the lines that belong there (every way of saying them: anything else in
 * the place is stale) and the lines wanted now. A course holds every line it says, the school's own included.
 */
const places = [];
const everyPlace = [];
for (const course of courses) {
  const voice = await ask(`/api/courses/${course}/voice`);
  const own = { name: course, folder: (id) => join(voice.folder, id), lines: new Map(), wanted: new Map() };
  let chosen = null;
  let anyExercise = null;
  if (exercises) {
    const all = (await ask(`/api/courses/${course}/syllabus`)).exercises;
    anyExercise = said(all);
    chosen = said(all.filter((e) => exercises.includes(e.exerciseId)));
  }
  for (const line of voice.lines) {
    own.lines.set(line.file, line.text);
    if (chosen && !(chosen.has(line.text) || !anyExercise.has(line.text))) continue;
    own.wanted.set(line.file, line.text);
  }
  everyPlace.push(own);
  if (!onlyCourse || onlyCourse === course) places.push(own);
}

const ids = readdirSync(ROOT, { withFileTypes: true })
  .filter((entry) => entry.isDirectory() && existsSync(join(ROOT, entry.name, 'pack.json')) && (!only || entry.name === only))
  .map((entry) => entry.name);
// The default voice is recorded first, so it never has less than another voice.
ids.sort((a, b) => (a === 'us' ? 0 : 1) - (b === 'us' ? 0 : 1) || a.localeCompare(b));
if (!ids.length) throw new Error(`No voice to record: ${ROOT}/<id>/pack.json is missing.`);
const count = places.reduce((sum, place) => sum + place.wanted.size, 0);
console.log(`${count} lines are wanted${exercises ? `, those of ${exercises.join(', ')} and of no exercise` : ''}, in ${places.map((p) => p.name).join(', ')}.`);

/** The lines already counted as to be recorded, by voice. */
const counted = {};
for (const id of ids) {
  // What the voice is (the ElevenLabs voice and its label) is said once, at the repo root.
  const chosenVoice = JSON.parse(readFileSync(join(ROOT, id, 'pack.json'), 'utf8'));
  for (const place of places) await recordVoice(id, chosenVoice, place);
}

async function recordVoice(id, chosenVoice, { name: placeName, folder, lines, wanted }) {
  const PACK = folder(id);
  const MANIFEST = join(PACK, 'pack.json');
  const { voice } = chosenVoice;
  const pack = existsSync(MANIFEST) ? JSON.parse(readFileSync(MANIFEST, 'utf8')) : {};
  const sameVoice = pack.recordedWith?.id === voice.id && pack.recordedWith?.model === voice.model;
  const recorded = sameVoice ? (pack.lines ?? {}) : {};

  const stale = existsSync(PACK) ? readdirSync(PACK).filter((f) => f.endsWith('.mp3') && !(lines.has(f.slice(0, -4)) && recorded[f.slice(0, -4)])) : [];
  const missing = [...wanted].filter(([name]) => !(recorded[name] && existsSync(join(PACK, `${name}.mp3`))));
  const todo = missing.slice(0, limit);
  // What costs: a line no course has in this voice yet, counted once though several courses say it.
  const planned = (counted[id] ??= new Set());
  const paid = todo.filter(([name]) => !elsewhere(name) && !planned.has(name));
  paid.forEach(([name]) => planned.add(name));
  const characters = paid.reduce((sum, [, text]) => sum + text.length, 0);

  console.log(`\n${id} in ${placeName}: ${voice.name} (${voice.model}).`);
  if (!sameVoice && pack.recordedWith) console.log('The voice has changed: every line is recorded again.');
  console.log(`Missing: ${missing.length}. To record: ${paid.length} lines, ${characters} characters; to copy from another course: ${todo.length - paid.length}. To remove: ${stale.length} files.`);
  if (dry || (!todo.length && !stale.length)) return;

  mkdirSync(PACK, { recursive: true });
  for (const file of stale) rmSync(join(PACK, file));

  const save = () => {
    const kept = Object.fromEntries(Object.entries(recorded).filter(([name]) => lines.has(name)).sort(([a], [b]) => a.localeCompare(b)));
    writeFileSync(MANIFEST, JSON.stringify({ label: chosenVoice.label, voice, recordedWith: { id: voice.id, model: voice.model }, lines: kept }, null, 2) + '\n');
  };

  /** The same line in the same voice, as another course already has it recorded with this voice: copied, never paid for again. */
  function elsewhere(name) {
    for (const other of everyPlace) {
      const from = other.folder(id);
      const manifest = join(from, 'pack.json');
      if (from === PACK || !existsSync(join(from, `${name}.mp3`)) || !existsSync(manifest)) continue;
      const theirs = JSON.parse(readFileSync(manifest, 'utf8'));
      if (theirs.recordedWith?.id === voice.id && theirs.recordedWith?.model === voice.model && theirs.lines?.[name]) return join(from, `${name}.mp3`);
    }
    return null;
  }

  async function record([name, text]) {
    const had = elsewhere(name);
    if (had) {
      copyFileSync(had, join(PACK, `${name}.mp3`));
      recorded[name] = text;
      copied++;
      return;
    }

    for (let attempt = 1; ; attempt++) {
      try {
        writeFileSync(join(PACK, `${name}.mp3`), await speak(text, { voiceId: voice.id, modelId: voice.model, format: FORMAT, settings: voice.settings }));
        recorded[name] = text;
        return;
      } catch (error) {
        if (attempt === 4 || !/HTTP (429|5\d\d)/.test(error.message)) throw error;
        await new Promise((r) => setTimeout(r, attempt * 3000));
      }
    }
  }

  let done = 0;
  let copied = 0;
  let failed;
  const queue = [...todo];
  async function worker() {
    while (queue.length && !failed) {
      try {
        await record(queue.shift());
        if (++done % 25 === 0) { save(); console.log(`${done} of ${todo.length}`); }
      } catch (error) {
        failed = error;
      }
    }
  }
  await Promise.all(Array.from({ length: AT_ONCE }, worker));
  save();
  console.log(`Recorded ${done - copied} lines into ${PACK}, and copied ${copied} from another course.`);
  if (failed) throw failed;
}
