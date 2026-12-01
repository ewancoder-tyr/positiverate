import {
  Component,
  Injector,
  afterNextRender,
  computed,
  inject,
  input,
  linkedSignal,
  signal,
  untracked,
} from '@angular/core';
import { ChecklistMarks } from './checklist-marks';
import { Checklist } from './model';
import { ListView, nextIncomplete, progress, view } from './view';

const NONE: ReadonlySet<string> = new Set();
const CONFIRM_MS = 3000;

/** One checklist, run a list at a time: marking a list's last line folds it and opens the next. */
@Component({
  selector: 'app-checklist-board',
  styleUrl: './checklist-board.scss',
  template: `
    @for (group of groups(); track group.id) {
      @let shut = folded().has(group.id);
      <section class="group">
        <h2>
          <button type="button" class="group-head" [attr.aria-expanded]="!shut" (click)="fold(group.id)">
            <span class="name">{{ group.title }}</span>
            <span class="count">{{ group.complete }}/{{ group.lists.length }}</span>
          </button>
        </h2>
        @if (!shut) {
          @for (list of group.lists; track list.id) {
            @let open = opened() === list.id;
            <article class="list" [id]="'list-' + list.id" [class.complete]="list.complete" [class.open]="open">
              <h3>
                <button
                  type="button"
                  class="list-head"
                  [attr.aria-expanded]="open"
                  (click)="opened.set(open ? null : list.id)"
                >
                  <span class="name">{{ list.title }}</span>
                  <span class="count">
                    @if (list.complete) {
                      ✓
                    } @else {
                      {{ list.checked }}/{{ list.lines.length }}
                    }
                  </span>
                </button>
              </h3>
              @if (open) {
                @if (list.when) {
                  <p class="when">{{ list.when }}</p>
                }
                @if (details() && list.why) {
                  <p class="why">{{ list.why }}</p>
                }
                <ul class="lines">
                  @for (line of list.lines; track line.key) {
                    @let more = line.detail || line.note;
                    @let told = details() || shown().has(line.key);
                    <li [class.done]="line.done">
                      <button
                        type="button"
                        class="line"
                        role="checkbox"
                        [attr.aria-checked]="line.done"
                        (click)="toggle(list.id, line.key)"
                      >
                        <span class="item">{{ line.item }}</span>
                        <span class="action">{{ line.action }}</span>
                      </button>
                      @if (more && !details()) {
                        <button
                          type="button"
                          class="more"
                          [attr.aria-expanded]="told"
                          [attr.aria-label]="'About ' + line.item"
                          (click)="show(line.key)"
                        >
                          i
                        </button>
                      }
                      @if (more && told) {
                        <div class="about">
                          @if (line.detail) {
                            <p>{{ line.detail }}</p>
                          }
                          @if (line.note) {
                            <p class="note">{{ line.note }}</p>
                          }
                        </div>
                      }
                    </li>
                  }
                </ul>
                <div class="list-actions">
                  @if (list.checked) {
                    <button type="button" (click)="mark(list, false)">Reset</button>
                  }
                  @if (!list.complete) {
                    <button type="button" (click)="mark(list, true)">Check all</button>
                  }
                </div>
              }
            </article>
          }
        }
      </section>
    }
    @if (all().checked) {
      <div class="tally">
        <span>{{ all().checked }} of {{ all().total }} checked</span>
        <button type="button" [class.armed]="armed()" (click)="resetAll()">
          {{ armed() ? 'Tap again to reset' : 'Reset all' }}
        </button>
      </div>
    }
  `,
})
export class ChecklistBoard {
  readonly checklist = input.required<Checklist>();
  /** Starts every key of this checklist's marks, keeping them apart from any other checklist's. */
  readonly scope = input.required<string>();
  readonly variant = input<string>();
  /** Every line's how and why laid open, for reading through. */
  readonly details = input(false);
  /** The list to open first, by id. Without one, the first list with something left. */
  readonly focus = input<string>();

  private readonly marks = inject(ChecklistMarks);
  private readonly injector = inject(Injector);

  protected readonly groups = computed(() =>
    view(this.checklist(), this.scope(), this.variant(), (key) => this.marks.has(key)),
  );
  protected readonly all = computed(() => progress(this.groups()));

  /** One list is open at a time. Chosen again only when another checklist or list is asked for, never by a mark. */
  protected readonly opened = linkedSignal<unknown, string | null>({
    source: () => [this.checklist(), this.focus()],
    computation: () => this.focus() ?? untracked(() => nextIncomplete(this.groups())),
  });
  protected readonly folded = signal(NONE);
  /** Lines whose how and why the pilot asked to read. */
  protected readonly shown = signal(NONE);
  /** Reset all clears a whole flight's marks, so it takes a second tap. */
  protected readonly armed = signal(false);
  private disarm?: ReturnType<typeof setTimeout>;

  constructor() {
    afterNextRender(() => {
      if (this.focus()) this.reveal(this.focus()!);
    });
  }

  protected fold(group: string): void {
    this.folded.update((set) => flipped(set, group));
  }

  protected show(key: string): void {
    this.shown.update((set) => flipped(set, key));
  }

  protected toggle(list: string, key: string): void {
    this.marks.toggle(key);
    this.moveOnFrom(list);
  }

  protected mark(list: ListView, on: boolean): void {
    this.marks.mark(
      list.lines.map((line) => line.key),
      on,
    );
    this.moveOnFrom(list.id);
  }

  protected resetAll(): void {
    clearTimeout(this.disarm);
    if (!this.armed()) {
      this.armed.set(true);
      this.disarm = setTimeout(() => this.armed.set(false), CONFIRM_MS);
      return;
    }
    this.armed.set(false);
    this.marks.clear(`${this.scope()}/`);
    this.shown.set(NONE);
    this.folded.set(NONE);
    this.open(nextIncomplete(this.groups()));
  }

  private moveOnFrom(list: string): void {
    const now = this.groups()
      .flatMap((group) => group.lists)
      .find((candidate) => candidate.id === list);
    if (now?.complete) this.open(nextIncomplete(this.groups(), list));
  }

  private open(list: string | null): void {
    this.opened.set(list);
    const group = this.groups().find((candidate) => candidate.lists.some((own) => own.id === list));
    if (group && this.folded().has(group.id)) this.fold(group.id);
    if (list) afterNextRender(() => this.reveal(list), { injector: this.injector });
  }

  private reveal(list: string): void {
    document.getElementById(`list-${list}`)?.scrollIntoView({ block: 'start', behavior: 'smooth' });
  }
}

function flipped(set: ReadonlySet<string>, key: string): ReadonlySet<string> {
  const next = new Set(set);
  if (!next.delete(key)) next.add(key);
  return next;
}
