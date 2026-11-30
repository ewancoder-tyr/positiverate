import { Json, JsonObject, isObject } from './shape-values';

/**
 * Edits to a task of an exercise as an author thinks of it: a step with the line the instructor says for it, and the checks that grade it.
 * A step's line is the task's guide entry given once the step before is done ("start" for the first), so adding, moving, renaming,
 * and removing a step keep the guide and the checks in step with it.
 */

function list(value: Json | undefined): Json[] {
  return Array.isArray(value) ? value : [];
}

function objects(value: Json | undefined): JsonObject[] {
  return list(value).filter(isObject);
}

export function tasksOf(exercise: Json | undefined): JsonObject[] {
  return isObject(exercise) ? objects(exercise['tasks']) : [];
}

/** The other patterns have no steps. */
export function isSequence(task: JsonObject): boolean {
  return isObject(task['pattern']) && task['pattern']['kind'] === 'sequence';
}

export function stepsOf(task: JsonObject): JsonObject[] {
  return isObject(task['pattern']) ? objects(task['pattern']['steps']) : [];
}

export function checksOf(task: JsonObject): JsonObject[] {
  return objects(task['checks']);
}

function withSteps(task: JsonObject, steps: JsonObject[]): JsonObject {
  return { ...task, pattern: { ...(isObject(task['pattern']) ? task['pattern'] : { kind: 'sequence' }), steps } };
}

/** What a step's line waits for: the step before it being done, or the start. */
function cueOf(steps: JsonObject[], index: number): string {
  const before = steps[index - 1]?.['id'];
  return typeof before === 'string' ? before : 'start';
}

/** An announced step's line waits for the announcement, which comes once its announce conditions are met. */
function announced(step: JsonObject | undefined): string {
  return `ann:${String(step?.['id'])}`;
}

/** Undefined when the instructor says nothing for the step. An announced step has its line at its announcement. */
function lineOf(task: JsonObject, index: number): JsonObject | undefined {
  const steps = stepsOf(task);
  const guide = objects(task['guide']);
  return guide.find((entry) => entry['after'] === announced(steps[index])) ?? guide.find((entry) => entry['after'] === cueOf(steps, index));
}

/** Null when nothing is said. */
export function saidAt(task: JsonObject, index: number): string | null {
  const say = lineOf(task, index)?.['say'];
  return typeof say === 'string' ? say : null;
}

/** Those that name the step as their step or measure from it. */
export function checksAt(task: JsonObject, stepId: Json | undefined): JsonObject[] {
  return typeof stepId === 'string' ? checksOf(task).filter((check) => check['step'] === stepId || check['fromStep'] === stepId) : [];
}

/** When the text changes and the instructor said that same text, the line follows it. */
export function setStep(task: JsonObject, index: number, step: JsonObject): JsonObject {
  const before = stepsOf(task)[index];
  const renamed = before && typeof step['id'] === 'string' && step['id'] !== before['id'] ? renameStep(task, index, step['id']) : task;
  const follows = before && step['text'] !== before['text'] && saidAt(renamed, index) === before['text'];
  const changed = withSteps(renamed, stepsOf(renamed).map((s, at) => (at === index ? step : s)));
  return follows && typeof step['text'] === 'string' ? setSaid(changed, index, step['text']) : changed;
}

/** An empty text removes the line. */
export function setSaid(task: JsonObject, index: number, say: string): JsonObject {
  const line = lineOf(task, index);
  const guide = objects(task['guide']);
  if (!say.trim()) return { ...task, guide: guide.filter((entry) => entry !== line) };
  if (line) return { ...task, guide: guide.map((entry) => (entry === line ? { ...entry, say } : entry)) };
  const step = stepsOf(task)[index];
  const waits = Array.isArray(step?.['announce']) && step['announce'].length ? announced(step) : cueOf(stepsOf(task), index);
  return { ...task, guide: [...guide, { after: waits, say }] };
}

/** Renames everything in the task that names the step: the line after it, the checks on it, and a failure during it. */
function renameStep(task: JsonObject, index: number, id: string): JsonObject {
  const old = stepsOf(task)[index]?.['id'];
  const named = (thing: JsonObject, ...properties: string[]) => Object.fromEntries(Object.entries(thing).map(([name, value]) => [name, properties.includes(name) && value === old ? id : value]));
  return {
    ...withSteps(task, stepsOf(task).map((s, at) => (at === index ? { ...s, id } : s))),
    guide: objects(task['guide']).map((entry) => (entry['after'] === `ann:${String(old)}` ? { ...entry, after: `ann:${id}` } : named(entry, 'after'))),
    checks: checksOf(task).map((check) => named(check, 'step', 'fromStep')),
    ...('failures' in task ? { failures: objects(task['failures']).map((failure) => named(failure, 'step')) } : {}),
  };
}

/** Each step keeps its line: what a line waits for is written again from the new order. */
function reordered(task: JsonObject, order: JsonObject[]): JsonObject {
  const steps = stepsOf(task);
  const lines = new Map(steps.map((step, at) => [step, lineOf(task, at)] as const));
  const own = new Set([...lines.values()].filter((line) => line !== undefined));
  const others = objects(task['guide']).filter((entry) => !own.has(entry));
  const again = order.flatMap((step, at) => { const line = lines.get(step); return line ? [line['after'] === announced(step) ? line : { ...line, after: cueOf(order, at) }] : []; });
  return { ...withSteps(task, order), guide: [...again, ...others] };
}

export function moveStep(task: JsonObject, index: number, by: -1 | 1): JsonObject {
  const steps = [...stepsOf(task)];
  const to = index + by;
  if (to < 0 || to >= steps.length) return task;
  [steps[index], steps[to]] = [steps[to], steps[index]];
  return reordered(task, steps);
}

/** Its line and the checks that look at it go with it. */
export function removeStep(task: JsonObject, index: number): JsonObject {
  const steps = stepsOf(task);
  const gone = steps[index];
  const line = lineOf(task, index);
  // Its line is taken out once the others have been written again: until then it is what tells the lines apart.
  const again = reordered(task, steps.filter((_, at) => at !== index));
  const without = { ...again, guide: objects(again['guide']).filter((entry) => entry !== line) };
  const checks = new Set(checksAt(task, gone?.['id']));
  return { ...without, checks: checksOf(task).filter((check) => !checks.has(check)) };
}

/** The word, or the word with the first free number. */
export function freeId(task: JsonObject, word: string): string {
  const taken = new Set([...stepsOf(task), ...checksOf(task)].map((thing) => thing['id']));
  if (!taken.has(word)) return word;
  for (let n = 2; ; n++) if (!taken.has(`${word}-${n}`)) return `${word}-${n}`;
}

/** For a folded list: what is called for, or the id. */
export function stepSummary(step: JsonObject): string {
  const text = step['text'];
  return typeof text === 'string' && text ? text : String(step['id'] ?? '');
}
