import { Component, computed, input, output, signal } from '@angular/core';
import { AddPreset, PresetStep } from './add-preset';
import { Block } from './block';
import { FieldInfo } from './contracts';
import { MAIN } from './editor-layout';
import { checksAt, checksOf, freeId, isSequence, moveStep, removeStep, saidAt, setSaid, setStep, stepSummary, stepsOf } from './exercise-edit';
import { Fields } from './fields';
import { StepTask, taskWithPreset } from './preset-step';
import { FormContext, Json, JsonObject, ValueKind, isObject, startOf } from './shape-values';
import { ValueForm } from './value-form';

const STEP: ValueKind = { type: 'object', of: 'StepSpec' };
const TASK: ValueKind = { type: 'object', of: 'TaskSpec' };
const CHECK: ValueKind = { type: 'check' };
const PATTERN: ValueKind = { type: 'pattern' };

/** Steps in the order the instructor calls them, each with what is said and when it is done, and under them what is graded. */
@Component({
  selector: 'app-task-editor',
  styleUrl: './task-editor.scss',
  imports: [Block, Fields, ValueForm, AddPreset],
  template: `
    <app-fields [kind]="taskKind" [value]="task()" [context]="context()" [main]="main.TaskSpec" [hide]="drawnHere" part="main" (changed)="changed.emit($event)" />

    @if (sequence()) {
      <div class="part">
        <h4>Steps <span class="muted small">The instructor calls each in turn. A step is done when its targets have held.</span></h4>
        @for (step of steps(); track $index) {
          <app-block [label]="'Step ' + ($index + 1)" [title]="summary(step)" [note]="text(step['id'])" tone="step" [value]="step" ordered [first]="$first" [last]="$last" removable [startOpen]="opened() === step['id']"
            (changed)="stepChanged($index, $event)" (move)="changed.emit(move(task(), $index, $event))" (remove)="removeStepAt($index)">
            <ng-template>
              <div class="lines">
                <label>
                  <span class="eyebrow">Shown to the pilot</span>
                  <textarea rows="2" [value]="text(step['text'])" (change)="stepChanged($index, with(step, 'text', $any($event.target).value))"></textarea>
                </label>
                <label>
                  <span class="eyebrow">The instructor says</span>
                  <textarea rows="2" [value]="said($index) ?? ''" placeholder="Nothing is said for this step." (change)="changed.emit(setSaid(task(), $index, $any($event.target).value))"></textarea>
                </label>
              </div>
              <app-fields [kind]="stepKind" [value]="step" [context]="context()" [main]="main.StepSpec" [hide]="['text']" (changed)="stepChanged($index, $event)" />
              @if (gradedAt(step); as graded) {
                @if (graded.length) { <p class="muted small graded">Graded at this step: {{ graded.join(', ') }}.</p> }
              }
            </ng-template>
          </app-block>
        }
        <div class="adders">
          <button type="button" class="add" (click)="addStep()">+ Add a step</button>
          <button type="button" class="add" [class.on]="presets()" [attr.aria-expanded]="presets()" (click)="presets.set(!presets())">+ Add a step from a preset</button>
        </div>
        @if (presets()) {
          <div class="preset">
            <app-add-preset [tasks]="asStepTask()" [fields]="fields()" [categories]="categories()" [fromSim]="fromSim()" (add)="addPreset($event)" />
            @if (problem(); as p) { <p class="problem" role="alert">{{ p }}</p> }
          </div>
        }
      </div>
    } @else {
      <div class="part">
        <h4>How it is flown <span class="muted small">This task is found in the flight by a pattern, not called step by step.</span></h4>
        <app-value-form [kind]="patternKind" [value]="task()['pattern']" [context]="context()" (changed)="changed.emit(with(task(), 'pattern', $event))" />
      </div>
    }

    <div class="part">
      <h4>Graded <span class="muted small">What the debrief marks, and what the score is made of.</span></h4>
      @for (check of checks(); track $index) {
        <app-block label="Check" [title]="text(check['label'])" [note]="text(check['type'])" tone="check" [value]="check" ordered [first]="$first" [last]="$last" removable [startOpen]="opened() === check['id']"
          (changed)="checkChanged($index, $event)" (move)="moveCheck($index, $event)" (remove)="removeCheck($index)">
          <ng-template>
            <app-fields [kind]="checkKind" [value]="check" [context]="context()" [main]="main.check" (changed)="checkChanged($index, $event)" />
          </ng-template>
        </app-block>
      } @empty {
        <p class="muted small">Nothing is graded in this task yet.</p>
      }
      <div class="adders"><button type="button" class="add" (click)="addCheck()">+ Add a check</button></div>
    </div>

    <app-fields [kind]="taskKind" [value]="task()" [context]="context()" [main]="main.TaskSpec" [hide]="drawnHere" part="advanced" (changed)="changed.emit($event)" />
  `,
})
export class TaskEditor {
  readonly task = input.required<JsonObject>();
  readonly context = input.required<FormContext>();
  readonly fields = input.required<readonly FieldInfo[]>();
  readonly categories = input.required<readonly string[]>();
  /** The host has a sim a preset can take a value from. */
  readonly fromSim = input(false);
  readonly changed = output<Json>();

  protected readonly main = MAIN;
  protected readonly stepKind = STEP;
  protected readonly taskKind = TASK;
  protected readonly checkKind = CHECK;
  protected readonly patternKind = PATTERN;
  /** Drawn by this component, so kept out of the task's Advanced. */
  protected readonly drawnHere = ['pattern', 'checks'];
  protected readonly summary = stepSummary;
  protected readonly move = moveStep;
  protected readonly setSaid = setSaid;

  protected readonly sequence = computed(() => isSequence(this.task()));
  protected readonly steps = computed(() => stepsOf(this.task()));
  protected readonly checks = computed(() => checksOf(this.task()));
  protected readonly presets = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** The step or check just added starts unfolded. */
  protected readonly opened = signal<string | null>(null);
  protected readonly asStepTask = computed<StepTask[]>(() => {
    const last = this.steps().at(-1)?.['id'];
    return [{ id: this.text(this.task()['id']), title: this.text(this.task()['title']), ...(typeof last === 'string' ? { last } : {}) }];
  });

  protected text(value: Json | undefined): string {
    return typeof value === 'string' ? value : '';
  }

  protected with(thing: JsonObject, name: string, value: Json): JsonObject {
    return { ...thing, [name]: value };
  }

  protected said(index: number): string | null {
    return saidAt(this.task(), index);
  }

  /** As the debrief calls them. */
  protected gradedAt(step: JsonObject): string[] {
    return checksAt(this.task(), step['id']).map((check) => this.text(check['label']) || this.text(check['id']));
  }

  protected stepChanged(index: number, step: Json): void {
    if (isObject(step)) this.changed.emit(setStep(this.task(), index, step));
  }

  /** The instructor's line starts the same as the step's text. */
  protected addStep(): void {
    const id = freeId(this.task(), 'step');
    const step = { ...(startOf(STEP, this.context()) as JsonObject), id, text: 'What the pilot is to do.' };
    this.opened.set(id);
    this.changed.emit(taskWithPreset(this.task(), { step, checks: [] }));
  }

  protected addPreset({ made }: PresetStep): void {
    try {
      const task = taskWithPreset(this.task(), made);
      this.problem.set(null);
      this.presets.set(false);
      this.opened.set(this.text(made.step['id']));
      this.changed.emit(task);
    } catch (e) {
      this.problem.set((e as Error).message);
    }
  }

  protected removeStepAt(index: number): void {
    const step = this.steps()[index];
    const graded = this.gradedAt(step);
    const also = graded.length ? `\n\nThe checks that look at it go with it: ${graded.join(', ')}.` : '';
    if (window.confirm(`Delete step ${index + 1}, “${stepSummary(step)}”?${also}`)) this.changed.emit(removeStep(this.task(), index));
  }

  private withChecks(checks: Json[]): void {
    this.changed.emit({ ...this.task(), checks });
  }

  protected checkChanged(index: number, check: Json): void {
    this.withChecks(this.checks().map((c, at) => (at === index ? check : c)));
  }

  protected moveCheck(index: number, by: -1 | 1): void {
    const checks = [...this.checks()];
    [checks[index], checks[index + by]] = [checks[index + by], checks[index]];
    this.withChecks(checks);
  }

  protected removeCheck(index: number): void {
    if (window.confirm(`Delete the check “${this.text(this.checks()[index]['label'])}”?`)) this.withChecks(this.checks().filter((_, at) => at !== index));
  }

  /** Starts as a deviation check, the commonest. */
  protected addCheck(): void {
    const id = freeId(this.task(), 'check');
    const start = startOf(CHECK, this.context()) as JsonObject;
    const deviation: JsonObject = this.context().kinds.check.some((k) => k.name === 'deviation') ? { type: 'deviation', id, label: 'New check', field: 'altitudeFtMsl', limit: 100, unit: ' ft' } : { ...start, id, label: 'New check' };
    this.opened.set(id);
    this.withChecks([...this.checks(), deviation]);
  }
}
