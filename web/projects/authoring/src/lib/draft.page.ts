import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthoringApi } from './authoring-api';
import { AUTHORING_HOST } from './authoring-host';
import { Block } from './block';
import { AddLessonRequest, AuthoringState, DraftDetail, DraftFile, EngineInfo, LessonSummary } from './contracts';
import { isCourseId } from './course-id';
import { DraftFiles } from './draft-files';
import { DraftHistory } from './draft-history';
import { FILES, MAIN } from './editor-layout';
import { Fields } from './fields';
import { CourseOutline } from './outline';
import { FormContext, Json, ValueKind } from './shape-values';

const MANIFEST: ValueKind = { type: 'object', of: 'CourseManifest' };
const COURSE_FILE = 'course.json';
const MANIFEST_FILE = 'manifest.json';

/** A change to the syllabus is saved as it is made, and can be undone. */
@Component({
  selector: 'app-draft',
  styleUrl: './draft.page.scss',
  imports: [RouterLink, Block, Fields, CourseOutline, DraftFiles, DraftHistory],
  template: `
    <a class="back small" routerLink="..">← Make a course</a>
    @if (draft(); as d) {
      <header class="page-head">
        <p class="eyebrow">Course @if (d.unfinished) { <span class="wip">Unfinished</span> }</p>
        <h1>{{ d.title }}</h1>
        <p class="mono small muted meta">
          {{ d.id }}@if (d.version) { · version {{ d.version }} }
          @if (d.clonedFrom; as from) { · copied from {{ from.id }}, version {{ from.version }} }
          @if (d.inSchool) { · in the school: {{ d.inSchoolTrial ? 'a trial' : 'version ' + d.inSchool + ', published' }} }
        </p>
      </header>

      @if (d.problem; as p) {
        <div class="state refused" role="alert">
          <b>A school would refuse this course</b>
          <span>{{ p }}</span>
        </div>
      } @else {
        <div class="state ready">
          <b>Ready to fly</b>
          <span class="muted">{{ d.stages }} {{ d.stages === 1 ? 'stage' : 'stages' }} · {{ d.lessons }} {{ d.lessons === 1 ? 'lesson' : 'lessons' }} · {{ d.exercises }} flown</span>
        </div>
      }

      <div class="tools">
        @if (abilities()?.tryInSchool) {
          <button type="button" class="primary" [disabled]="busy() || !!d.problem" title="Puts the course into the school as it stands, to be flown and debriefed. No version changes." (click)="tryInSchool()">{{ trying() ? 'Putting it into the school…' : 'Try in the school' }}</button>
          @if (tried()) { <button type="button" class="ghost" (click)="host.openCourse(d.id)">Open it in the school</button> }
          <button type="button" class="ghost" [disabled]="busy() || !!d.problem" title="Puts the finished course into the school as its next version, to be exported from the Courses page. Only publishing changes the version." (click)="publish()">Publish version {{ d.nextVersion }}</button>
        }
        <app-draft-history [draft]="d" [disabled]="busy()" (stepped)="refresh($event.draft)" />
        @if (saving()) { <span class="small muted" role="status">Saving…</span> }
      </div>
      @if (tried() && !publishedNow()) { <p class="small said" role="status">It is in the school now.</p> }
      @if (publishedNow(); as v) { <p class="small said" role="status">Version {{ v }} is published.</p> }
      @if (problem(); as p) { <p class="problem" role="alert">{{ p }}</p> }

      <h2>Syllabus <span class="muted small">Stages, their sections, and the lessons of each in the order they are taken. Open a lesson to edit it.</span></h2>
      @if (course() !== undefined) {
        <app-course-outline [course]="course()" [all]="lessons()" [disabled]="busy()" (changed)="saveCourse($event)" (addLesson)="addLesson($event)" (removeLesson)="removeLesson($event)" />
      } @else {
        <p class="muted">The course’s course.json cannot be read as it is. <a routerLink="file" [queryParams]="{ path: 'course.json' }">Mend it as JSON</a>.</p>
      }

      <h2>The course</h2>
      @if (context(); as c) {
        <app-block label="Details" [title]="d.title" tone="stage" [value]="manifest()" (changed)="editManifest($event)">
          <ng-template>
            <app-fields [kind]="manifestKind" [value]="manifest()" [context]="c" [main]="main.CourseManifest" (changed)="editManifest($event)" />
            <div class="save"><button type="button" class="primary" [disabled]="busy() || !manifestChanged()" (click)="saveManifest()">Save the details</button></div>
          </ng-template>
        </app-block>
      }
      <ul class="tiles">
        @for (t of tiles(); track t.path) {
          <li>
            <a class="tile" [class.absent]="!t.present" routerLink="file" [queryParams]="t.present ? { path: t.path } : { path: t.path, new: t.path }">
              <b>{{ t.title }}</b>
              <span class="muted small">{{ t.about }}</span>
              <span class="small go">{{ t.present ? 'Edit' : '+ Add' }}</span>
            </a>
          </li>
        }
        <li>
          <div class="tile">
            <b>Exams</b>
            <span class="muted small">Written exams. A milestone names the one that ends its stage.</span>
            <span class="exams">
              @for (e of exams(); track e) { <a class="mono small" routerLink="file" [queryParams]="{ path: 'exams/' + e + '.json' }">{{ e }}</a> }
            </span>
            <span class="new-exam">
              <input type="text" class="mono" spellcheck="false" maxlength="64" placeholder="name-of-a-new-exam" aria-label="A new exam’s name" #exam (input)="typed.set(exam.value)" />
              <a class="small" [class.off]="!valid(exam.value)" routerLink="file" [queryParams]="{ path: 'exams/' + exam.value + '.json', new: 'exams/*.json' }" (click)="valid(exam.value) || $event.preventDefault()">+ Add</a>
            </span>
          </div>
        </li>
      </ul>

      <details class="advanced">
        <summary>Advanced: every file of the course</summary>
        <p class="muted small">A course is a folder of JSON files. Each can be opened here as it is.</p>
        @if (kinds().length) { <app-draft-files [files]="files()" [kinds]="kinds()" /> }
      </details>

      <div class="actions quiet">
        <a class="quiet" [href]="api.archiveUrl(d.id)" download>Save as a file</a>
        <button type="button" class="remove" [disabled]="busy()" (click)="remove()">Delete the course</button>
      </div>
    } @else if (problem(); as p) {
      <p class="empty muted">Unable: {{ p }}</p>
    } @else {
      <p class="muted" role="status">Standby, reading the course…</p>
    }
  `,
})
export class DraftPage {
  readonly id = input.required<string>();

  protected readonly host = inject(AUTHORING_HOST);
  protected readonly api = inject(AuthoringApi);
  private readonly router = inject(Router);
  protected readonly main = MAIN;
  protected readonly manifestKind = MANIFEST;
  protected readonly valid = isCourseId;

  protected readonly draft = signal<DraftDetail | null>(null);
  protected readonly abilities = signal<AuthoringState['abilities'] | null>(null);
  private readonly engine = signal<EngineInfo | null>(null);
  protected readonly busy = signal(false);
  /** A change to the syllabus is being written. */
  protected readonly saving = signal(false);
  protected readonly trying = signal(false);
  /** The course was put into the school from this page. */
  protected readonly tried = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** The version published from this page just now. */
  protected readonly publishedNow = signal<number | null>(null);
  protected readonly files = signal<DraftFile[]>([]);
  protected readonly lessons = signal<LessonSummary[]>([]);
  /** As `course.json` holds it. Undefined while that file is not JSON. */
  protected readonly course = signal<Json | undefined>(undefined);
  protected readonly manifest = signal<Json | undefined>(undefined);
  protected readonly manifestChanged = signal(false);
  /** Read by nothing: written so the link beside the field follows the typing. */
  protected readonly typed = signal('');

  /** From the engine's description. */
  protected readonly kinds = computed(() => this.engine()?.files ?? []);
  protected readonly context = computed<FormContext | null>(() => {
    const engine = this.engine();
    return engine && { shapes: engine.shapes, kinds: { check: engine.checks, condition: engine.conditions, pattern: engine.patterns }, fields: engine.fields };
  });
  /** The single files a course can hold beside its syllabus and its details. */
  protected readonly tiles = computed(() =>
    this.kinds()
      .filter((kind) => !kind.name.includes('*') && kind.name !== MANIFEST_FILE && FILES[kind.name])
      .map((kind) => ({ path: kind.name, ...FILES[kind.name], present: this.files().some((file) => file.path === kind.name) })),
  );
  protected readonly exams = computed(() => this.files().filter((file) => file.kind === 'exams/*.json').map((file) => file.path.replace(/^.*\//, '').replace(/\.json$/, '')));

  constructor() {
    this.api.engine().then(
      (engine) => this.engine.set(engine),
      () => undefined,
    );
    this.api.state().then(
      (state) => this.abilities.set(state.abilities),
      () => undefined,
    );
    effect(() => {
      this.id();
      untracked(() => void this.read());
    });
  }

  private async read(): Promise<void> {
    try {
      await this.refresh(await this.api.draft(this.id()));
    } catch (e) {
      this.problem.set((e as Error).message);
    }
  }

  /** Called after a start, an undo, and a lesson added or deleted. */
  protected async refresh(draft: DraftDetail): Promise<void> {
    this.draft.set(draft);
    const json = (path: string) => this.api.file(this.id(), path).then((file) => JSON.parse(file.text) as Json).catch(() => undefined);
    const [files, lessons, course, manifest] = await Promise.all([this.api.files(this.id()), this.api.lessons(this.id()), json(COURSE_FILE), json(MANIFEST_FILE)]);
    this.files.set(files);
    this.lessons.set(lessons);
    this.course.set(course);
    this.manifest.set(manifest);
    this.manifestChanged.set(false);
  }

  /** Shown at once, then written. A failed write reads the course again. */
  protected async saveCourse(course: Json): Promise<void> {
    this.course.set(course);
    this.saving.set(true);
    if (await this.run(async () => this.draft.set(await this.api.saveFile(this.id(), COURSE_FILE, JSON.stringify(course, null, 2))))) this.problem.set(null);
    else await this.read();
    this.saving.set(false);
  }

  protected async addLesson(request: AddLessonRequest): Promise<void> {
    let draft: DraftDetail | undefined;
    if (await this.run(async () => (draft = await this.api.addLesson(this.id(), request)))) await this.refresh(draft!);
  }

  protected async removeLesson(lesson: string): Promise<void> {
    let draft: DraftDetail | undefined;
    if (await this.run(async () => (draft = await this.api.removeLesson(this.id(), lesson)))) await this.refresh(draft!);
  }

  protected editManifest(value: Json): void {
    this.manifest.set(value);
    this.manifestChanged.set(true);
  }

  protected async saveManifest(): Promise<void> {
    if (await this.run(async () => this.draft.set(await this.api.saveFile(this.id(), MANIFEST_FILE, JSON.stringify(this.manifest(), null, 2))))) this.manifestChanged.set(false);
  }

  protected async tryInSchool(): Promise<void> {
    this.trying.set(true);
    if (await this.run(() => this.api.tryInSchool(this.id()))) {
      this.tried.set(true);
      await this.read();
    }
    this.trying.set(false);
  }

  protected async publish(): Promise<void> {
    this.publishedNow.set(null);
    let version = 0;
    if (await this.run(async () => (version = (await this.api.publish(this.id())).version))) {
      this.publishedNow.set(version);
      this.tried.set(true);
      await this.read();
    }
  }

  protected async remove(): Promise<void> {
    const inSchool = this.draft()?.inSchool ? '\n\nThe copy in the school stays.' : '';
    if (!window.confirm(`Delete the course you are working on, ${this.draft()?.title}?\n\nIts files are deleted for good.${inSchool}`)) return;
    if (await this.run(() => this.api.remove(this.id()))) await this.router.navigate([this.router.url.split('?')[0].replace(/\/[^/]+$/, '')]);
  }

  private async run(action: () => Promise<unknown>): Promise<boolean> {
    this.busy.set(true);
    this.problem.set(null);
    try {
      await action();
      return true;
    } catch (e) {
      this.problem.set((e as Error).message);
      return false;
    } finally {
      this.busy.set(false);
    }
  }
}
