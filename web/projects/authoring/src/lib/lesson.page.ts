import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthoringApi } from './authoring-api';
import { Block } from './block';
import { AuthoringState, DraftDetail, DraftFile, EngineInfo, HistoryStep } from './contracts';
import { kindOf } from './course-outline';
import { DraftHistory } from './draft-history';
import { MAIN } from './editor-layout';
import { tasksOf } from './exercise-edit';
import { Fields } from './fields';
import { JsonValue } from './json-value';
import { ReferenceLists, referencesOf } from './reference-lists';
import { Regrade } from './regrade';
import { FormContext, Json, JsonObject, ValueKind, isObject } from './shape-values';
import { TaskEditor } from './task-editor';

const LESSON: ValueKind = { type: 'object', of: 'Lesson' };
const EXERCISE: ValueKind = { type: 'object', of: 'ExerciseSpec' };
const VIEW = 'authoring.view';

/**
 * The lesson and its exercise are two files edited as one thing and saved together.
 * Each block and each file can also be edited as JSON.
 */
@Component({
  selector: 'app-lesson',
  styleUrl: './lesson.page.scss',
  imports: [RouterLink, Block, Fields, TaskEditor, JsonValue, DraftHistory, ReferenceLists, Regrade],
  template: `
    <a class="back small" routerLink="../..">← {{ draft()?.title ?? id() }}</a>
    @if (loaded()) {
      <header class="page-head">
        <p class="eyebrow"><span class="kind" [class]="kind().tone">{{ kind().word }} lesson</span> <span class="mono">{{ lesson() }}</span></p>
        <h1>{{ title() }}</h1>
      </header>

      <div class="tools">
        <div class="views" role="radiogroup" aria-label="How to edit">
          <button type="button" role="radio" [attr.aria-checked]="!asJson()" [class.on]="!asJson()" (click)="show(false)">Editor</button>
          <button type="button" role="radio" [attr.aria-checked]="asJson()" [class.on]="asJson()" (click)="show(true)">JSON</button>
        </div>
        <button type="button" class="primary" [disabled]="busy() || !changed()" (click)="save()">{{ busy() ? 'Saving…' : 'Save' }}</button>
        @if (draft(); as d) { <app-draft-history [draft]="d" [disabled]="busy()" (stepped)="stepped($event)" /> }
        @if (changed()) { <span class="small unsaved" role="status">Not saved yet</span> } @else if (saved()) { <span class="small" role="status">Saved.</span> }
      </div>
      @if (problem(); as p) { <p class="problem" role="alert">{{ p }}</p> }
      @if (verdict(); as v) { <p class="problem verdict" role="status"><b>Saved, and a school would refuse the course as it stands:</b> {{ v }}</p> }

      @if (asJson()) {
        <h2 class="file mono">lessons/{{ lesson() }}.json</h2>
        <app-json-value tall [value]="lessonValue()" [label]="'The lesson as JSON'" (changed)="editLesson($event)" />
        @if (exercise() !== undefined) {
          <h2 class="file mono">exercises/{{ lesson() }}.json</h2>
          <app-json-value tall [value]="exercise()" [label]="'The exercise as JSON'" (changed)="editExercise($event)" />
        }
      } @else if (context(); as c) {
        <app-reference-lists [references]="references()" />
        <div class="blocks">
          <app-block label="Briefing" title="What the pilot reads" tone="lesson" [value]="lessonValue()" startOpen (changed)="editLesson($event)">
            <ng-template><app-fields [kind]="lessonKind" [value]="lessonValue()" [context]="c" [main]="main.Lesson" (changed)="editLesson($event)" /></ng-template>
          </app-block>

          @if (exercise() !== undefined) {
            <app-block label="Flight" title="Where it starts" tone="flight" [value]="exercise()" startOpen (changed)="editExercise($event)">
              <ng-template><app-fields [kind]="exerciseKind" [value]="exercise()" [context]="c" [main]="main.ExerciseSpec" [hide]="['tasks']" (changed)="editExercise($event)" /></ng-template>
            </app-block>

            <h2>Tasks <span class="muted small">What is flown, in order. Each task is steps the instructor calls, and checks that grade them.</span></h2>
            @for (task of tasks(); track $index) {
              <app-block [label]="'Task ' + ($index + 1)" [title]="text(task['title'])" [note]="text(task['id'])" tone="task" [value]="task" ordered [first]="$first" [last]="$last" removable [startOpen]="tasks().length <= 2 || $index === addedTask()"
                (changed)="editTask($index, $event)" (move)="moveTask($index, $event)" (remove)="removeTask($index)">
                <ng-template>
                  <app-task-editor [task]="task" [context]="c" [fields]="engine()!.fields" [categories]="engine()!.strictnessCategories" [fromSim]="abilities()?.captureFromSim ?? false" (changed)="editTask($index, $event)" />
                </ng-template>
              </app-block>
            }
            <button type="button" class="add" (click)="addTask()">+ Add a task</button>

            @if (abilities()?.regradeRecordings) {
              <app-block label="Check your work" title="Grade a recording again with this exercise">
                <ng-template><app-regrade [draftId]="id()" [exerciseId]="lesson()" [unsaved]="changed()" /></ng-template>
              </app-block>
            }
          } @else {
            <p class="muted not-flown">This lesson is read and ticked by hand. Nothing in it is flown or graded.</p>
          }
        </div>
      }

      <button type="button" class="remove" [disabled]="busy()" (click)="remove()">Delete this lesson</button>
    } @else if (problem(); as p) {
      <p class="empty muted">Unable: {{ p }}</p>
    } @else {
      <p class="muted" role="status">Standby, reading the lesson…</p>
    }
  `,
})
export class LessonPage {
  readonly id = input.required<string>();
  readonly lesson = input.required<string>();

  private readonly api = inject(AuthoringApi);
  private readonly router = inject(Router);
  protected readonly main = MAIN;
  protected readonly lessonKind = LESSON;
  protected readonly exerciseKind = EXERCISE;

  protected readonly engine = signal<EngineInfo | null>(null);
  protected readonly draft = signal<DraftDetail | null>(null);
  protected readonly abilities = signal<AuthoringState['abilities'] | null>(null);
  protected readonly loaded = signal(false);
  protected readonly lessonValue = signal<Json | undefined>(undefined);
  /** Undefined when the lesson is not flown. */
  protected readonly exercise = signal<Json | undefined>(undefined);
  private readonly lessonChanged = signal(false);
  private readonly exerciseChanged = signal(false);
  protected readonly changed = computed(() => this.lessonChanged() || this.exerciseChanged());
  protected readonly asJson = signal(remembered());
  protected readonly busy = signal(false);
  protected readonly saved = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** Why a school would refuse the course after the last save. */
  protected readonly verdict = signal<string | null>(null);
  /** The task just added starts unfolded. */
  protected readonly addedTask = signal(-1);

  protected readonly title = computed(() => { const value = this.lessonValue(); return (isObject(value) && this.text(value['title'])) || this.lesson(); });
  protected readonly kind = computed(() => { const value = this.lessonValue(); return kindOf({ kind: isObject(value) ? this.text(value['kind']) : '', flown: this.exercise() !== undefined }); });
  protected readonly tasks = computed(() => tasksOf(this.exercise()));
  protected readonly context = computed<FormContext | null>(() => {
    const engine = this.engine();
    return engine && { shapes: engine.shapes, kinds: { check: engine.checks, condition: engine.conditions, pattern: engine.patterns }, fields: engine.fields };
  });

  private readonly files = signal<DraftFile[]>([]);
  private readonly entries = signal<Json | undefined>(undefined);
  private readonly variables = signal<Json | undefined>(undefined);
  protected readonly references = computed(() => referencesOf(this.files(), this.entries(), this.variables(), this.exercise()));

  constructor() {
    effect(() => {
      this.id();
      this.lesson();
      untracked(() => void this.read());
    });
  }

  private get lessonPath(): string {
    return `lessons/${this.lesson()}.json`;
  }

  private get exercisePath(): string {
    return `exercises/${this.lesson()}.json`;
  }

  private async read(): Promise<void> {
    this.loaded.set(false);
    this.problem.set(null);
    try {
      this.engine.set(await this.api.engine());
      const files = await this.api.files(this.id());
      this.files.set(files);
      await this.readFiles();
      this.draft.set(await this.api.draft(this.id()));
      this.loaded.set(true);
      void this.readCourse();
    } catch (e) {
      this.problem.set((e as Error).message);
    }
  }

  private async readFiles(): Promise<void> {
    this.lessonValue.set(JSON.parse((await this.api.file(this.id(), this.lessonPath)).text) as Json);
    const flown = this.files().some((file) => file.path === this.exercisePath);
    this.exercise.set(flown ? (JSON.parse((await this.api.file(this.id(), this.exercisePath)).text) as Json) : undefined);
    this.lessonChanged.set(false);
    this.exerciseChanged.set(false);
  }

  /** None of this is needed to edit. */
  private async readCourse(): Promise<void> {
    const json = (path: string) =>
      this.files().some((file) => file.path === path) ? this.api.file(this.id(), path).then((file) => JSON.parse(file.text) as Json, () => undefined) : Promise.resolve(undefined);
    this.abilities.set(await this.api.state().then((state) => state.abilities, () => null));
    this.entries.set(await json('entries.json'));
    this.variables.set(await json('variables.json'));
  }

  protected text(value: Json | undefined): string {
    return typeof value === 'string' ? value : '';
  }

  protected show(json: boolean): void {
    this.asJson.set(json);
    try {
      localStorage.setItem(VIEW, json ? 'json' : 'editor');
    } catch {
      // The choice is then not remembered.
    }
  }

  protected editLesson(value: Json): void {
    this.lessonValue.set(value);
    this.lessonChanged.set(true);
    this.saved.set(false);
  }

  protected editExercise(value: Json): void {
    this.exercise.set(value);
    this.exerciseChanged.set(true);
    this.saved.set(false);
  }

  private withTasks(tasks: Json[], parts?: Json): void {
    const exercise = this.exercise();
    if (isObject(exercise)) this.editExercise({ ...exercise, tasks, ...(parts === undefined ? {} : { parts }) });
  }

  protected editTask(index: number, task: Json): void {
    this.withTasks(this.tasks().map((t, at) => (at === index ? task : t)));
  }

  protected moveTask(index: number, by: -1 | 1): void {
    const tasks = [...this.tasks()];
    [tasks[index], tasks[index + by]] = [tasks[index + by], tasks[index]];
    this.withTasks(tasks);
  }

  /** Where an exercise has parts, a task is in exactly one: a new task goes into the last, a removed one out of all. */
  private parts(change: (ids: Json[], last: boolean) => Json[]): Json | undefined {
    const exercise = this.exercise();
    const parts = isObject(exercise) && Array.isArray(exercise['parts']) ? exercise['parts'] : undefined;
    return parts?.map((part, at) => (isObject(part) && Array.isArray(part['tasks']) ? { ...part, tasks: change(part['tasks'], at === parts.length - 1) } : part));
  }

  /** Flown step by step, with one step to start from. */
  protected addTask(): void {
    const taken = new Set(this.tasks().map((task) => task['id']));
    let id = 'task';
    for (let n = 2; taken.has(id); n++) id = `task-${n}`;
    const text = 'What the pilot is to do.';
    const task: JsonObject = {
      id, title: 'New task', how: [], notice: [],
      guide: [{ after: 'start', say: text }],
      pattern: { kind: 'sequence', steps: [{ id: 'step', text, conditions: [], holdSeconds: 5, manual: true }] },
      checks: [],
    };
    this.addedTask.set(this.tasks().length);
    this.withTasks([...this.tasks(), task], this.parts((ids, last) => (last ? [...ids, id] : ids)));
  }

  protected removeTask(index: number): void {
    const task = this.tasks()[index];
    if (!window.confirm(`Delete task ${index + 1}, “${this.text(task['title'])}”, with its steps and checks?`)) return;
    this.withTasks(this.tasks().filter((_, at) => at !== index), this.parts((ids) => ids.filter((id) => id !== task['id'])));
  }

  protected async save(): Promise<void> {
    this.busy.set(true);
    this.problem.set(null);
    try {
      let draft = this.draft();
      if (this.lessonChanged()) {
        draft = await this.api.saveFile(this.id(), this.lessonPath, JSON.stringify(this.lessonValue(), null, 2));
        this.lessonChanged.set(false);
      }
      if (this.exerciseChanged() && this.exercise() !== undefined) {
        draft = await this.api.saveFile(this.id(), this.exercisePath, JSON.stringify(this.exercise(), null, 2));
        this.exerciseChanged.set(false);
      }
      this.draft.set(draft);
      this.verdict.set(draft?.problem ?? null);
      this.saved.set(true);
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }

  /** When the step touched this lesson its files are read again. A lesson that is gone leads back to the course. */
  protected async stepped(step: HistoryStep): Promise<void> {
    this.draft.set(step.draft);
    this.verdict.set(step.draft.problem ?? null);
    if (step.path !== this.lessonPath && step.path !== this.exercisePath) return;

    this.saved.set(false);
    try {
      this.files.set(await this.api.files(this.id()));
      await this.readFiles();
    } catch {
      await this.toCourse();
    }
  }

  protected async remove(): Promise<void> {
    const flown = this.exercise() !== undefined ? ' and its exercise' : '';
    if (!window.confirm(`Delete the lesson “${this.title()}”${flown} from the course?\n\nUndo on the course's page brings it back.`)) return;
    this.busy.set(true);
    try {
      await this.api.removeLesson(this.id(), this.lesson());
      await this.toCourse();
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }

  private toCourse(): Promise<boolean> {
    return this.router.navigate([this.router.url.split('?')[0].replace(/\/lesson\/[^/]+$/, '')]);
  }
}

function remembered(): boolean {
  try {
    return localStorage.getItem(VIEW) === 'json';
  } catch {
    return false;
  }
}
