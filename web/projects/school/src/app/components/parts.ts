import { ExerciseSpec, GradeResult, PartSpec, TaskSpec } from '../api.service';
import { StepTargetsView } from './step-targets';

/** The parts an exercise is flown in. An exercise that lists none is one part holding every task. */
export function partsOf(spec: ExerciseSpec): PartSpec[] {
  return spec.parts?.length ? spec.parts : [{ id: 'main', title: '', tasks: spec.tasks.map((t) => t.id) }];
}

/** Where the aircraft is placed and the weather for one part. A part that names its own has that; otherwise the exercise's. */
export function simOf(spec: ExerciseSpec, partId: string | undefined): Pick<ExerciseSpec, 'setUp' | 'weather'> {
  const part = spec.parts?.find((p) => p.id === partId);
  return { setUp: part?.setUp ?? spec.setUp, weather: spec.weather ? (part?.weather ?? spec.weather) : spec.weather };
}

/** Whether the exercise is flown part by part, each with its own grade. */
export function inParts(spec: ExerciseSpec): boolean {
  return partsOf(spec).length > 1;
}

/** The tasks of one part, in the order they are flown. An unknown part gives the first. */
export function tasksOfPart(spec: ExerciseSpec, partId: string | undefined): TaskSpec[] {
  const parts = partsOf(spec);
  const part = parts.find((p) => p.id === partId) ?? parts[0];
  return spec.tasks.filter((t) => part.tasks.includes(t.id));
}

/** "Part 2 of 4 · Ailerons and adverse yaw", or nothing for an exercise flown in one piece. */
export function partLabel(spec: ExerciseSpec, partId: string | undefined): string {
  const parts = partsOf(spec);
  const at = parts.findIndex((p) => p.id === partId);
  return parts.length > 1 && at >= 0 ? `Part ${at + 1} of ${parts.length} · ${parts[at].title}` : '';
}

export function nextPart(spec: ExerciseSpec, partId: string | undefined): PartSpec | undefined {
  const parts = partsOf(spec);
  const at = parts.findIndex((p) => p.id === partId);
  return at >= 0 ? parts[at + 1] : undefined;
}

/**
 * The grade of a try that has just been completed, as rows: every graded check with what was flown, failed ones first.
 * Steps that were simply done are left out, and a check that wasn't judged shows no mark.
 */
export function resultRows(spec: ExerciseSpec, grade: GradeResult): StepTargetsView {
  const steps = new Set(spec.tasks.flatMap((t) => (t.pattern.kind === 'sequence' ? t.pattern.steps.map((s) => `${t.id}/${s.id}`) : [])));
  const checks = grade.tasks.flatMap((t) => t.checks.filter((c) => !steps.has(`${t.taskId}/${c.id}`) || c.status === 'fail'));
  const order = { fail: 0, noted: 1, pass: 2 } as Record<string, number>;
  const judged = checks.filter((c) => c.status in order).sort((a, b) => order[a.status] - order[b.status]);
  const marked = checks.filter((c) => c.status === 'manual').length;
  return {
    goals: judged.map((c) => ({ label: c.label, target: c.expected, actual: c.actual, met: c.status !== 'fail', noted: c.status === 'noted' })),
    live: true,
    text: marked ? `${marked} more to confirm yourself in the debrief` : undefined,
  };
}
