import { hasNotes } from '../format';
import { ExerciseSpec, LiveAttempt, TaskSpec } from '../api.service';
import { TOP_LEVEL } from '../mastery';
import { nextPart, partLabel, partsOf, resultRows, tasksOfPart } from './parts';
import { stepsOf } from '../syllabus.service';
import { StepTargetsView, stepFor, stepPreview, stepProgress, stepWaitingFor, textTargets } from './step-targets';

export interface FlyView {
  /** Where in the exercise this is: "Step 2 of 5", with the part and the task's name when there is more than one. */
  place: string;
  say: string;
  targets: StepTargetsView;
  next?: string;
  done: boolean;
  /** The part just flown was not passed. */
  failed?: boolean;
  /** The mastery level the try is flown for, when above 1. */
  level?: number;
  /** Set when the step in force waits for the student to say it is done: what to send when they do. */
  confirm?: { taskId: string; stepId: string };
}

/** No rows at all: a step flown without help, or a part whose result waits for the debrief. */
const NOTHING: StepTargetsView = { goals: [], live: false };

/** The first line of the task after this one, for "Next". */
function firstOf(task: TaskSpec | undefined): string | undefined {
  return task?.guide[0]?.say;
}

/** Without a recording it is the exercise's first step, so the student can read what is coming. */
export function flyView(spec: ExerciseSpec, attempt: LiveAttempt | undefined): FlyView | null {
  const view = stepView(spec, attempt);
  const level = attempt?.level ?? 1;
  return view && level > 1 ? { ...view, level } : view;
}

function stepView(spec: ExerciseSpec, attempt: LiveAttempt | undefined): FlyView | null {
  const tasks = tasksOfPart(spec, attempt?.partId).filter((t) => t.guide.length);
  if (!tasks.length) return null;
  const part = partLabel(spec, attempt?.partId ?? partsOf(spec)[0].id);
  // At the top level nothing is judged in sight: the result waits for the debrief.
  const unseen = (attempt?.level ?? 1) >= TOP_LEVEL;
  if (attempt?.done && unseen) {
    return { place: part || 'Done', say: 'Done. You will see how it went in the debrief.', targets: { goals: [], live: false }, done: true };
  }
  if (attempt?.done && part && attempt.grade) {
    const passed = attempt.grade.passed;
    const next = nextPart(spec, attempt.partId);
    return {
      place: part,
      say: `${passed ? (hasNotes(attempt.grade) ? '✓ Part passed with notes' : '✓ Part passed') : '✗ Part not passed'} · ${attempt.grade.score.toFixed(0)}`,
      targets: resultRows(spec, attempt.grade),
      next: next ? `Part ${partsOf(spec).indexOf(next) + 1}, ${next.title}, when you choose it.` : 'That was the last part. Fly it again, or end the recording.',
      done: true,
      failed: !passed,
    };
  }
  if (attempt?.done) return { place: 'All done', say: 'Start another try, or end when you’re ready.', targets: { goals: [], live: false }, done: true };

  const guideOf = (task: TaskSpec) => attempt?.guide?.find((g) => g.taskId === task.id);
  const at = Math.max(0, tasks.findIndex((t) => !guideOf(t)?.complete));
  const task = tasks[at];
  const startsIn = attempt?.grade?.tasks.find((r) => r.taskId === task.id)?.startsInS;
  if (startsIn !== undefined && tasks[at - 1]?.opening) return pauseView(part, tasks[at - 1], task, startsIn, attempt?.help === false || unseen);
  const index = Math.min(guideOf(task)?.current ?? 0, task.guide.length - 1);
  const line = task.guide[index];
  const current = attempt?.grade?.tasks.find((r) => r.taskId === task.id)?.current;
  // The step being flown is shown, even when no line of its own has been said: its targets and readings are what the student needs.
  const step = (current && stepsOf(task)?.find((s) => s.id === current.stepId)) || stepFor(task, line.say, index);
  const flown = step && current?.stepId === step.id ? stepProgress(step, current) : undefined;

  const number = `Step ${index + 1} of ${task.guide.length}`;
  // Without help only the call is shown, and the names of the targets the step still waits for: no readings, limits, hold, or what comes next.
  // Grading goes on the same.
  const unaided = attempt?.help === false || unseen;
  const waiting = step && current?.stepId === step.id ? stepWaitingFor(current) : NOTHING;
  return {
    place: [part, tasks.filter((t) => !t.opening).length > 1 || (!part && tasks.length > 1) ? task.title : '', number].filter(Boolean).join(' · '),
    say: line.say,
    // A line that belongs to no step shows what it says to aim for.
    targets: unaided ? waiting : (flown ?? (step ? stepPreview(step, task.throughout ?? []) : textTargets(line.goals ?? []))),
    next: unaided ? undefined : (task.guide[index + 1]?.say ?? firstOf(tasks[at + 1])),
    done: false,
    confirm: attempt && step?.confirm && current?.stepId === step.id ? { taskId: task.id, stepId: step.id } : undefined,
  };
}

/**
 * The few seconds between the opening task and the first call: nothing is graded, and the student holds what was just established.
 * Its targets stay in sight without readings, and the call to come is shown as next.
 */
function pauseView(part: string, opening: TaskSpec, task: TaskSpec, startsInS: number, unaided: boolean): FlyView {
  const step = stepsOf(opening)?.[0];
  if (unaided) return { place: [part, `Starting in ${Math.ceil(startsInS)} s`].filter(Boolean).join(' · '), say: 'Established. Hold it there.', targets: NOTHING, done: false };
  return {
    place: [part, `Starting in ${Math.ceil(startsInS)} s`].filter(Boolean).join(' · '),
    say: 'Established. Hold it there.',
    targets: step ? { ...stepPreview(step), text: 'Not graded. Keep it steady while the exercise begins.' } : { goals: [], live: false },
    next: task.guide[0]?.say,
    done: false,
  };
}
