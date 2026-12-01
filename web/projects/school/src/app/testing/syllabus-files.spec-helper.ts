import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { Course, CourseChecklists, CourseManifest, CoursePage, ExerciseSpec, FieldInfo, PlacedLesson, TheoryTopic } from '../api/contracts';

/** A lesson as its file holds it, before the course gives it a place. */
type Lesson = Omit<PlacedLesson, 'stage' | 'code' | 'section'>;

/** C172 PPL: First Solo, the course the tests show unless they name another. */
export const FIRST_SOLO = 'positive-rate-ppl';

/** C172 PPL: Advanced, unfinished and kept in `drafts/`: the stages that have no exam and the exercises on the ground. */
export const ADVANCED = 'positive-rate-ppl-advanced';

/** C172 PPL: Extreme conditions: the lesson that fails the engine, and the parts with a place and a weather of their own. */
export const EXTREME = 'positive-rate-ppl-extreme';

/** C172 PPL: Visual navigation: the exercises flown on the ground, step by step, each step with its targets. */
export const NAVIGATION = 'positive-rate-ppl-navigation';

/** C172 IFR: Instrument flying: the exercises flown by the panel alone. */
export const INSTRUMENT = 'positive-rate-ifr';

/** Our own courses. What must hold of every lesson or exercise of ours is tested on each. */
export const OUR_COURSES = [FIRST_SOLO, NAVIGATION, INSTRUMENT, EXTREME, ADVANCED];

const folder = (course: string) => join(process.cwd(), '..', course === ADVANCED ? 'drafts' : 'courses', course);

interface Variable {
  id: string;
  value: number;
}

const ONES = 'zero one two three four five six seven eight nine ten eleven twelve thirteen fourteen fifteen sixteen seventeen eighteen nineteen'.split(' ');
const TENS = ['', '', 'twenty', 'thirty', 'forty', 'fifty', 'sixty', 'seventy', 'eighty', 'ninety'];

/** A whole number below a thousand as the prompts write it: "seventy five", "one hundred five". */
function words(n: number): string {
  if (n < 20) return ONES[n];
  const rest = n % 100;
  return [
    ...(n >= 100 ? [`${ONES[Math.floor(n / 100)]} hundred`] : []),
    ...(rest >= 20 ? [TENS[Math.floor(rest / 10)], ...(rest % 10 ? [ONES[rest % 10]] : [])] : rest > 0 ? [ONES[rest]] : []),
  ].join(' ');
}

/**
 * What the server does to an exercise as it reads it: puts the course's variables in. "$vy" where a number stands is the value,
 * and in a text "{vy}" is the value in figures, "{vy:words}" in words, "{vy:Words}" in words at the start of a sentence.
 */
function resolved<T>(value: T, variables: Map<string, number>): T {
  if (Array.isArray(value)) return value.map((v) => resolved(v, variables)) as T;
  if (value && typeof value === 'object') return Object.fromEntries(Object.entries(value).map(([k, v]) => [k, resolved(v, variables)])) as T;
  if (typeof value !== 'string') return value;
  if (value.startsWith('$')) return variables.get(value.slice(1)) as T;
  return value.replace(/\{([a-z0-9-]+)(?::(\w+))?\}/g, (_, id: string, form?: string) => {
    const n = variables.get(id)!;
    return !form ? String(n) : form === 'Words' ? words(n).replace(/^./, (c) => c.toUpperCase()) : words(n);
  }) as T;
}

function variablesFile(course: string): Map<string, number> {
  return new Map((JSON.parse(readFileSync(join(folder(course), 'variables.json'), 'utf8')) as Variable[]).map((v) => [v.id, v.value]));
}

function readAll<T>(folder: string): T[] {
  return readdirSync(folder)
    .filter((name) => name.endsWith('.json'))
    .map((name) => JSON.parse(readFileSync(join(folder, name), 'utf8')) as T);
}

/**
 * The exercises as the server sends them: each file as it is on disk, with its parts and their shared opening tasks put in.
 */
export function syllabusFiles(course = FIRST_SOLO): Record<string, ExerciseSpec> {
  const variables = variablesFile(course);
  const entries = resolved(JSON.parse(readFileSync(join(folder(course), 'entries.json'), 'utf8')) as Record<string, ExerciseSpec['tasks'][number]>, variables);
  return Object.fromEntries(readAll<ExerciseSpec>(join(folder(course), 'exercises')).map((s) => [s.exerciseId, withParts(resolved(s, variables), entries)]));
}

/**
 * What the server's reader does: an exercise that lists no parts is one part, and a part's entry puts its opening task first among its tasks.
 * An exercise that names no weather gets a clear sky, calm wind, and smooth air, and one that says null gets none.
 */
function withParts(spec: ExerciseSpec, entries: Record<string, ExerciseSpec['tasks'][number]>): ExerciseSpec {
  const whole = !spec.parts?.length;
  const listed = whole ? [{ id: 'main', title: '', entry: spec.entry, tasks: spec.tasks.map((t) => t.id) }] : spec.parts!;
  const tasks: ExerciseSpec['tasks'] = [];
  const parts = listed.map((part) => {
    const ids = [...part.tasks];
    if (part.entry) {
      const opening = { ...entries[part.entry], id: whole ? entries[part.entry].id : `${part.id}-${entries[part.entry].id}`, opening: true };
      tasks.push(opening);
      ids.unshift(opening.id);
    }
    tasks.push(...part.tasks.map((id) => spec.tasks.find((t) => t.id === id)!));
    return { ...part, tasks: ids };
  });
  const weather = spec.weather === undefined ? { windKt: 0, windFromDeg: 0, turbulence: 0 } : (spec.weather ?? undefined);
  return { ...spec, weather, tasks, parts };
}

export function lessonFiles(course = FIRST_SOLO): Lesson[] {
  return resolved(readAll<Lesson>(join(folder(course), 'lessons')), variablesFile(course));
}

/** The server's table of telemetry fields. */
export function fieldsFile(): FieldInfo[] {
  return JSON.parse(readFileSync(join(process.cwd(), '..', 'src', 'PositiveRate.Server', 'Engine', 'fields.json'), 'utf8')) as FieldInfo[];
}

export function manifestFile(course = FIRST_SOLO): CourseManifest {
  return JSON.parse(readFileSync(join(folder(course), 'manifest.json'), 'utf8')) as CourseManifest;
}

export function checklistsFile(course = FIRST_SOLO): CourseChecklists {
  return JSON.parse(readFileSync(join(folder(course), 'checklists.json'), 'utf8')) as CourseChecklists;
}

/** With the course's variables put in, as the server does. */
export function referenceFile(course = FIRST_SOLO): CoursePage {
  return resolved(JSON.parse(readFileSync(join(folder(course), 'reference.json'), 'utf8')) as CoursePage, variablesFile(course));
}

export function theoryFile(course = FIRST_SOLO): TheoryTopic[] {
  return JSON.parse(readFileSync(join(folder(course), 'theory.json'), 'utf8')) as TheoryTopic[];
}

/** The course as the server sends it: one that lists no practice has none. */
export function courseFile(course = FIRST_SOLO): Course {
  const file = JSON.parse(readFileSync(join(folder(course), 'course.json'), 'utf8')) as Course;
  return { ...file, practice: file.practice ?? [] };
}

/** A made-up course of plain lessons, one section per stage, for tests of how the app moves through a course. */
export function madeUpCourse(lessonsPerStage: number[]): { course: Course; lessons: PlacedLesson[]; exercises: ExerciseSpec[] } {
  const lessons = lessonsPerStage.flatMap((count, s) =>
    Array.from({ length: count }, (_, l): PlacedLesson => ({
      id: `lesson-${s + 1}-${l + 1}`, stage: s + 1, code: `1.${l + 1}`, section: `section-${s + 1}`, kind: 'effect', title: `Lesson ${s + 1}.${l + 1}`,
      tagline: '', briefing: '', setup: [], standards: [], targets: [], theory: [], context: { text: '', readMore: [] },
    })),
  );
  const stages = lessonsPerStage.map((_, s) => ({
    number: s + 1, title: `Stage ${s + 1}`, summary: '',
    sections: [{ id: `section-${s + 1}`, title: '', summary: '', theory: [], lessons: lessons.filter((l) => l.stage === s + 1).map((l) => l.id) }],
  }));
  return { course: { stages, practice: [] }, lessons, exercises: [] };
}
