import { Json, JsonObject, isObject } from './shape-values';

/** One step and the checks that grade it, as an exercise's file writes them. */
export interface AppliedPreset {
  readonly step: JsonObject;
  readonly checks: JsonObject[];
}

/** A task flown step by step, so a step can be added to it. */
export interface StepTask {
  readonly id: string;
  readonly title: string;
  /** A new step comes after it. Absent when the task has no step yet. */
  readonly last?: string;
}

function tasksOf(exercise: Json | undefined): JsonObject[] {
  return isObject(exercise) && Array.isArray(exercise['tasks']) ? exercise['tasks'].filter(isObject) : [];
}

function stepsOf(task: JsonObject): JsonObject[] {
  const pattern = task['pattern'];
  return isObject(pattern) && Array.isArray(pattern['steps']) ? pattern['steps'].filter(isObject) : [];
}

function list(value: Json | undefined): Json[] {
  return Array.isArray(value) ? value : [];
}

/** Only the tasks flown as a sequence of steps. */
export function stepTasks(exercise: Json | undefined): StepTask[] {
  return tasksOf(exercise)
    .filter((task) => isObject(task['pattern']) && task['pattern']['kind'] === 'sequence' && typeof task['id'] === 'string')
    .map((task) => {
      const last = stepsOf(task).at(-1)?.['id'];
      return {
        id: task['id'] as string,
        title: typeof task['title'] === 'string' && task['title'] ? task['title'] : (task['id'] as string),
        ...(typeof last === 'string' ? { last } : {}),
      };
    });
}

/**
 * Appends the step, its checks, and the instructor's line for it, said once the step before is done (or at the start, for a first step).
 * @throws Error when the task is not flown step by step, or an id the preset uses is taken: a step and a check may not share one either.
 */
export function taskWithPreset(task: JsonObject, made: AppliedPreset): JsonObject {
  if (!isObject(task['pattern'])) throw new Error(`The task '${String(task['id'])}' is not flown step by step.`);

  const steps = stepsOf(task);
  const taken = new Set([...steps, ...list(task['checks']).filter(isObject)].map((thing) => thing['id']));
  const clash = [made.step, ...made.checks].map((thing) => thing['id']).find((id) => taken.has(id));
  if (clash !== undefined) throw new Error(`The task already has a step or a check called '${String(clash)}'. Give the step another id.`);

  const before = steps.at(-1)?.['id'];
  return {
    ...task,
    guide: [...list(task['guide']), { after: typeof before === 'string' ? before : 'start', say: made.step['text'] ?? '' }],
    pattern: { ...task['pattern'], steps: [...list(task['pattern']['steps']), made.step] },
    checks: [...list(task['checks']), ...made.checks],
  };
}

/** @throws Error when the task is not there, or as taskWithPreset does. */
export function withPreset(exercise: Json, taskId: string, made: AppliedPreset): Json {
  const task = tasksOf(exercise).find((t) => t['id'] === taskId);
  if (!task || !isObject(task['pattern'])) throw new Error(`There is no task '${taskId}' flown step by step.`);

  const changed = taskWithPreset(task, made);
  return { ...(exercise as JsonObject), tasks: list((exercise as JsonObject)['tasks']).map((t) => (t === task ? changed : t)) };
}
