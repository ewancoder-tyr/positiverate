import { Component, input } from '@angular/core';
import { StepProgress, StepSpec, TaskSpec } from '../api.service';
import { Goal, describeActual, describeGoal, describeThroughout, goalLabel, goalOffset } from '../data/goals';
import { stepsOf } from '../syllabus.service';

export interface LiveGoal {
  label: string;
  target: string;
  actual: string;
  met: boolean;
  /** Graded and shown, but the step doesn't wait for it. */
  aim?: boolean;
  /** A result passed only within the check's relaxed limits: amber, a note on a pass. */
  noted?: boolean;
  /** Where the reading sits in its margin: 0 on target, ±1 at the edge. Absent for targets with no middle, such as "at least". */
  offset?: number;
}

export interface StepTargetsView {
  goals: LiveGoal[];
  /** True while the readings are live. Before that the goals are only the targets, and nothing is judged. */
  live: boolean;
  /** How much of the hold or the watching time is done, 0 to 100. */
  percent?: number;
  text?: string;
}

/** The needle stops here, in margins, when a reading is far outside. */
const NEEDLE_LIMIT = 2;

/** Guide lines speak the step texts in order. */
export function stepFor(task: TaskSpec, say: string, index: number): StepSpec | undefined {
  const steps = stepsOf(task);
  if (!steps) return undefined;
  return steps.find((s) => s.text === say) ?? (steps.length === task.guide.length ? steps[index] : undefined);
}

export function stepProgress(step: StepSpec, p: StepProgress): StepTargetsView {
  const goals = p.goals.map((g) => ({
    label: goalLabel(g.field),
    target: g.throughout ? describeThroughout(g) : describeGoal(g),
    actual: describeActual(g, g.actual),
    met: g.met,
    aim: g.aim,
    offset: goalOffset(g),
  }));
  // A step not called yet (its line waits for a height or a moment): the readings to fly toward, nothing judged.
  if (p.ahead) return { goals: goals.map((g) => ({ ...g, offset: undefined })), live: false, text: 'Coming up: not judged until it is called' };
  // Only the targets the step waits for decide what the hold line says.
  const waiting = goals.some((g) => !g.met && !g.aim);
  const holdLeft = Math.max(0, p.holdSeconds - p.heldS);
  const dwellLeft = p.minSeconds ? Math.max(0, p.minSeconds - p.elapsedS) : 0;
  const total = Math.max(p.holdSeconds, p.minSeconds ?? 0, 0.1);
  const done = step.manual ? p.elapsedS : Math.min(p.heldS, p.holdSeconds) + Math.max(0, total - p.holdSeconds - dwellLeft);
  const percent = Math.round(Math.min(100, (done / total) * 100));
  if (step.confirm) return { goals, live: true, text: 'Take your time. Press Done when you have it.' };
  let text: string;
  if (step.manual) text = `${Math.max(0, total - p.elapsedS).toFixed(0)} s left`;
  else if (waiting && step.grace && p.heldS > 0) text = `Outside the target: back within ${step.grace.seconds.toFixed(0)} s, or the hold starts again`;
  else if (waiting) text = 'Waiting for every target to be met';
  else if (holdLeft > 0) text = `Held ${p.heldS.toFixed(0)} of ${p.holdSeconds.toFixed(0)} s`;
  else text = `Keep watching, ${dwellLeft.toFixed(0)} s`;
  return { goals, live: true, percent, text };
}

/** Targets as rows with nothing read against them yet. */
function asked(conditions: Goal[], describe: (c: Goal) => string, aim: boolean): LiveGoal[] {
  return conditions.map((c) => ({ label: goalLabel(c.field), target: describe(c), actual: '', met: false, aim }));
}

/** The limits a task grades from start to end, as rows of their own. */
export function throughoutTargets(task: TaskSpec): StepTargetsView | undefined {
  return task.throughout?.length ? { goals: asked(task.throughout, describeThroughout, false), live: false } : undefined;
}

/**
 * A step before it is flown: its targets, with no readings and nothing judged yet.
 * With the task's whole-task limits, they are listed after the step's own, as they are once it is flown.
 */
export function stepPreview(step: StepSpec, throughout: Goal[] = []): StepTargetsView {
  const dwell = Math.max(step.holdSeconds, step.minSeconds ?? 0);
  if (step.confirm) return { goals: asked(throughout, describeThroughout, true), live: false, text: 'No hurry: it waits until you press Done.' };
  if (step.manual) return { goals: asked(throughout, describeThroughout, true), live: false, text: `Take ${dwell.toFixed(0)} s. You confirm this one yourself in the debrief.` };
  const held = step.holdSeconds >= 1 ? `Every target held for ${step.holdSeconds.toFixed(0)} s` : '';
  const min = step.minSeconds ? `Stays up at least ${step.minSeconds.toFixed(0)} s` : '';
  const grace = step.grace ? `Moments of up to ${step.grace.seconds.toFixed(0)} s are accepted at ${step.grace.within.map((c) => `${goalLabel(c.field).toLowerCase()} ${describeGoal(c)}`).join(', ')}` : '';
  return {
    goals: [...asked(step.conditions, describeGoal, false), ...asked(step.aims ?? [], describeGoal, true), ...asked(throughout, describeThroughout, true)],
    live: false,
    text: [held, min, grace].filter(Boolean).join('. ') || undefined,
  };
}

/** Things to achieve or to notice that are written as text and not measured: one row each, with nothing to read against. */
export function textTargets(lines: string[], text?: string): StepTargetsView {
  return { goals: lines.map((label) => ({ label, target: '', actual: '', met: false })), live: false, text };
}

/** Flown without help, a step due for this long without going on says what it waits for. Sooner, the list would only name the next thing to do. */
export const STUCK_SECONDS = 10;

/**
 * Only the names of the targets not met, with no reading, limit, or needle, so the student knows why the step doesn't go on.
 * Aims and limits held throughout are left out: the step doesn't wait for them. Empty before STUCK_SECONDS, and once all are met.
 */
export function stepWaitingFor(p: StepProgress): StepTargetsView {
  if (p.ahead || p.elapsedS < STUCK_SECONDS) return { goals: [], live: false };
  const labels = [...new Set(p.goals.filter((g) => !g.met && !g.aim && !g.throughout).map((g) => goalLabel(g.field)))];
  if (!labels.length) return { goals: [], live: false };
  return { goals: labels.map((label) => ({ label, target: '', actual: '', met: false })), live: true, text: 'The step waits for these' };
}

/** The lesson page and the in-flight view both show a step with this, so the two can't drift apart. */
@Component({
  selector: 'app-step-targets',
  styleUrl: './step-targets.scss',
  host: { '[class.dense]': 'dense()' },
  template: `
    @if (targets().goals.length) {
      <ul class="goals" [class.live]="targets().live">
        @for (g of targets().goals; track $index) {
          <li [class.met]="g.met" [class.aim]="g.aim" [class.noted]="g.noted">
            <i class="mark" aria-hidden="true">{{ !targets().live ? '·' : g.met ? '✓' : '✗' }}</i>
            <span class="label">{{ g.label }}@if (g.aim) { <small class="aim-note muted"> · graded, doesn’t hold the step</small> }</span>
            <span class="actual mono">{{ g.actual }}</span>
            @if (g.target) { <span class="target muted">{{ g.target }}</span> }
            @if (g.offset !== undefined) {
              <span class="gauge" aria-hidden="true"><span class="needle" [style.left.%]="needle(g.offset)"></span></span>
            }
          </li>
        }
      </ul>
    }
    @if (targets().percent !== undefined) {
      <span class="hold-bar" role="progressbar" [attr.aria-valuenow]="targets().percent" aria-valuemin="0" aria-valuemax="100"><span [style.width.%]="targets().percent"></span></span>
    }
    @if (targets().text; as t) { <p class="hold-text mono muted">{{ t }}</p> }
  `,
})
export class StepTargets {
  readonly targets = input.required<StepTargetsView>();
  /** Smaller type, for a step inside a list. */
  readonly dense = input(false, { transform: (value: boolean | string) => value !== false });

  /** Where the needle sits on its track, in percent. The middle half of the track is the margin. */
  protected needle(offset: number): number {
    return 50 + Math.max(-NEEDLE_LIMIT, Math.min(NEEDLE_LIMIT, offset)) * 25;
  }
}
