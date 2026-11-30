import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { AuthoringApi } from './authoring-api';
import { DraftDetail, DraftFile, EngineInfo, HistoryStep, KindParameter } from './contracts';
import { DraftHistory } from './draft-history';
import { FILES, MAIN } from './editor-layout';
import { Fields } from './fields';
import { JsonValue } from './json-value';
import { ReferenceLists, referencesOf } from './reference-lists';
import { FormContext, Json, isObject, startOf } from './shape-values';
import { ValueForm } from './value-form';

/** One file edited as a form made from the engine's description, or as JSON. Both edit the same value. */
@Component({
  selector: 'app-draft-file',
  styleUrl: './draft-file.page.scss',
  imports: [RouterLink, ValueForm, Fields, JsonValue, DraftHistory, ReferenceLists],
  template: `
    <a class="back small" routerLink="..">← {{ id() }}</a>
    <header class="page-head">
      @if (named(); as n) {
        <h1>{{ n.title }}</h1>
        <p class="muted small about">{{ n.about }} <span class="mono">{{ path() }}</span></p>
      } @else {
        <h1 class="mono">{{ path() }}</h1>
        @if (lessonId(); as l) { <p class="small about"><a [routerLink]="['..', 'lesson', l]">Open it in the lesson editor</a></p> }
      }
    </header>

    @if (loaded()) {
      <div class="tools">
        <div class="views" role="radiogroup" aria-label="How to edit">
          <button type="button" role="radio" [attr.aria-checked]="!asJson()" [class.on]="!asJson()" [disabled]="!kind()" (click)="asJson.set(false)">Form</button>
          <button type="button" role="radio" [attr.aria-checked]="asJson()" [class.on]="asJson()" (click)="asJson.set(true)">JSON</button>
        </div>
        <button type="button" class="primary" [disabled]="busy() || !changed()" (click)="save()">{{ busy() ? 'Saving…' : 'Save' }}</button>
        @if (draft(); as d) { <app-draft-history [draft]="d" [disabled]="busy()" (stepped)="stepped($event)" /> }
        @if (saved()) { <span class="small" role="status">Saved.</span> }
        @if (isNew() && !saved()) { <span class="small muted">A new file: it is written when you save.</span> }
      </div>
      @if (problem(); as p) { <p class="problem" role="alert">{{ p }}</p> }
      @if (verdict(); as v) {
        <p class="problem verdict" role="status"><b>Saved, and a school would refuse the course as it stands:</b> {{ v }}</p>
      }

      @if (asJson() || !kind()) {
        <app-json-value [value]="value()" (changed)="edit($event)" />
      } @else {
        <app-reference-lists [references]="references()" />
        @if (mainOf(); as main) {
          <app-fields [kind]="kind()!" [value]="value()" [context]="context()!" [main]="main" (changed)="edit($event)" />
        } @else {
          <app-value-form [kind]="kind()!" [value]="value()" [context]="context()!" (changed)="edit($event)" />
        }
      }

      @if (!required() && !isNew()) {
        <button type="button" class="remove" [disabled]="busy()" (click)="remove()">Delete this file</button>
      }
    } @else if (problem(); as p) {
      <p class="empty muted">Unable: {{ p }}</p>
    } @else {
      <p class="muted" role="status">Standby, reading the file…</p>
    }
  `,
})
export class DraftFilePage {
  readonly id = input.required<string>();
  /** From `?path=`. */
  readonly path = input.required<string>();
  /** The kind of a file to be started here (`?new=lessons/*.json`): it is not on disk yet. */
  readonly new = input<string>();

  private readonly api = inject(AuthoringApi);
  private readonly router = inject(Router);
  protected readonly engine = signal<EngineInfo | null>(null);
  protected readonly loaded = signal(false);
  protected readonly isNew = signal(false);
  protected readonly value = signal<Json | undefined>(undefined);
  /** As the engine names it: `lessons/*.json`. */
  private readonly kindName = signal<string | null>(null);
  protected readonly asJson = signal(false);
  protected readonly busy = signal(false);
  protected readonly changed = signal(false);
  protected readonly saved = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** It names what an undo and a redo would touch. */
  protected readonly draft = signal<DraftDetail | null>(null);
  /** Why a school would refuse the course after the last save. */
  protected readonly verdict = signal<string | null>(null);

  protected readonly context = computed<FormContext | null>(() => {
    const engine = this.engine();
    return engine && { shapes: engine.shapes, kinds: { check: engine.checks, condition: engine.conditions, pattern: engine.patterns }, fields: engine.fields };
  });
  private readonly files = signal<DraftFile[]>([]);
  /** As their files hold them, for the fields that name one. */
  private readonly entries = signal<Json | undefined>(undefined);
  private readonly variables = signal<Json | undefined>(undefined);
  protected readonly references = computed(() => referencesOf(this.files(), this.entries(), this.variables(), this.value()));

  private readonly described = computed<KindParameter | null>(() => this.engine()?.files.find((f) => f.name === this.kindName()) ?? null);
  /** Null while the engine does not describe the file, which is then edited as JSON. */
  protected readonly kind = computed(() => this.described());
  protected readonly required = computed(() => this.described()?.required ?? true);
  /** Only for the single files of a course. */
  protected readonly named = computed(() => FILES[this.path()]);
  /** A lesson's or an exercise's file is better edited on the lesson's page. */
  protected readonly lessonId = computed(() => /^(?:lessons|exercises)\/([^/]+)\.json$/.exec(this.path())?.[1] ?? null);
  protected readonly mainOf = computed(() => (MAIN as Readonly<Record<string, readonly string[]>>)[this.kind()?.of ?? ''] ?? null);

  constructor() {
    effect(() => {
      this.id();
      this.path();
      untracked(() => void this.read());
    });
  }

  private async read(): Promise<void> {
    this.loaded.set(false);
    this.problem.set(null);
    try {
      const engine = await this.api.engine();
      this.engine.set(engine);
      if (this.new()) {
        this.kindName.set(this.new()!);
        this.value.set(this.start());
        this.isNew.set(true);
        this.changed.set(true);
      } else {
        const file = await this.api.file(this.id(), this.path());
        this.kindName.set(file.kind);
        this.value.set(JSON.parse(file.text) as Json);
        this.isNew.set(false);
        this.changed.set(false);
      }
      this.draft.set(await this.api.draft(this.id()));
      this.loaded.set(true);
      void this.readCourse();
    } catch (e) {
      this.problem.set((e as Error).message);
    }
  }

  /** None of this is needed to edit, so a file that is missing or wrong offers nothing. */
  private async readCourse(): Promise<void> {
    // Only a file the course has is asked for, so a missing one doesn't show as an error in the browser's log.
    const json = (path: string) =>
      this.files().some((file) => file.path === path) ? this.api.file(this.id(), path).then((file) => JSON.parse(file.text) as Json, () => undefined) : Promise.resolve(undefined);
    this.files.set(await this.api.files(this.id()).catch(() => []));
    this.entries.set(await json('entries.json'));
    this.variables.set(await json('variables.json'));
  }

  /** Its required properties, with its id taken from the file's name where it has one. */
  private start(): Json {
    const kind = this.described();
    const value = kind ? startOf(kind, this.context()!) : {};
    const name = this.path().replace(/^.*\//, '').replace(/\.json$/, '');
    if (isObject(value)) for (const id of ['id', 'exerciseId']) if (id in value) value[id] = name;
    return value;
  }

  protected edit(value: Json): void {
    this.value.set(value);
    this.changed.set(true);
    this.saved.set(false);
  }

  protected async save(): Promise<void> {
    this.busy.set(true);
    this.problem.set(null);
    try {
      const draft = await this.api.saveFile(this.id(), this.path(), JSON.stringify(this.value(), null, 2));
      this.draft.set(draft);
      this.verdict.set(draft.problem ?? null);
      this.changed.set(false);
      this.saved.set(true);
      this.isNew.set(false);
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }

  /** When the step touched this file it is read again, and the page is left when the file is gone. */
  protected async stepped(step: HistoryStep): Promise<void> {
    this.draft.set(step.draft);
    this.verdict.set(step.draft.problem ?? null);
    if (step.path !== this.path()) return;

    this.saved.set(false);
    try {
      const file = await this.api.file(this.id(), this.path());
      this.value.set(JSON.parse(file.text) as Json);
      this.isNew.set(false);
      this.changed.set(false);
    } catch {
      await this.router.navigate([this.router.url.split('?')[0].replace(/\/file$/, '')]);
    }
  }

  protected async remove(): Promise<void> {
    if (!window.confirm(`Delete ${this.path()} from the course you are working on?`)) return;
    this.busy.set(true);
    try {
      await this.api.removeFile(this.id(), this.path());
      await this.router.navigate([this.router.url.split('?')[0].replace(/\/file$/, '')]);
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }
}
