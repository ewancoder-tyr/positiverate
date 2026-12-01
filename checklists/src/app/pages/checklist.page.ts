import { Component, computed, effect, inject, input, linkedSignal, signal, untracked } from '@angular/core';
import { Title } from '@angular/platform-browser';
import { RouterLink } from '@angular/router';
import { Checklist, ChecklistBoard } from '../../checklist';
import { ChecklistEditor } from '../editing/checklist-editor';
import { EditTools } from '../editing/edit-tools';
import { Edits } from '../editing/edits';
import { findAircraft } from '../library';
import { Preferences } from '../preferences';
import { keepScreenAwake } from '../screen-awake';

@Component({
  selector: 'app-checklist-page',
  imports: [RouterLink, ChecklistBoard, ChecklistEditor, EditTools],
  styleUrl: './checklist.page.scss',
  template: `
    <header class="top">
      <a class="back" routerLink="/" aria-label="All checklists">‹</a>
      <h1>{{ plane()?.name ?? 'Checklists' }}</h1>
      @if (shown()) {
        @if (editing()) {
          <button type="button" class="bar" [disabled]="!history().length" (click)="undo()">Undo</button>
        } @else {
          <button
            type="button"
            class="bar"
            [attr.aria-pressed]="preferences.details()"
            (click)="preferences.setDetails(!preferences.details())"
          >
            Details
          </button>
        }
        <button type="button" class="bar" [attr.aria-pressed]="editing()" (click)="editing.set(!editing())">
          {{ editing() ? 'Done' : 'Edit' }}
        </button>
      }
    </header>
    <main>
      @if (plane(); as plane) {
        @if (shown(); as shown) {
          @if (plane.checklists.length > 1) {
            <nav class="seg" aria-label="Checklist">
              @for (one of plane.checklists; track one.id) {
                <a
                  [routerLink]="['/', plane.id, one.id]"
                  [replaceUrl]="true"
                  [class.on]="one.id === shown.id"
                  [attr.aria-current]="one.id === shown.id ? 'page' : null"
                  >{{ one.title }}</a
                >
              }
            </nav>
          }
          @if (editing()) {
            @let original = builtIn()!;
            <app-edit-tools
              [aircraft]="plane.id"
              [checklist]="shown"
              [variants]="plane.variants ?? []"
              [edited]="edits.edited(plane.id, original)"
              [outdated]="edits.outdated(plane.id, original)"
              (imported)="change($event)"
              (restored)="change(original)"
            />
            <app-checklist-editor
              [checklist]="shown"
              [original]="original"
              [variants]="plane.variants ?? []"
              (changed)="change($event)"
            />
          } @else {
            @if (plane.variants; as variants) {
              <div class="seg" role="group" aria-label="Variant">
                @for (one of variants; track one.id) {
                  <button
                    type="button"
                    [class.on]="one.id === chosen()"
                    [attr.aria-pressed]="one.id === chosen()"
                    (click)="preferences.chooseVariant(plane.id, one.id)"
                  >
                    {{ one.label }}
                  </button>
                }
              </div>
            }
            @if (shown.rules?.length) {
              <ul class="rules">
                @for (rule of shown.rules; track rule) {
                  <li>{{ rule }}</li>
                }
              </ul>
            }
            <app-checklist-board
              [checklist]="shown"
              [scope]="plane.id + '/' + shown.id"
              [variant]="chosen()"
              [details]="preferences.details()"
              [focus]="list()"
            />
            @if (shown.source) {
              <p class="source">{{ shown.source }}</p>
            }
          }
        }
      }
      @if (!shown()) {
        <p class="missing">Unable: no such checklist. <a routerLink="/">All checklists</a></p>
      }
    </main>
  `,
})
export class ChecklistPage {
  /** The address: `/:aircraft/:checklist`, then optionally one of its lists to open. */
  readonly aircraft = input.required<string>();
  readonly checklist = input.required<string>();
  readonly list = input<string>();
  /** `?variant=steam` in a link chooses the variant, as if the pilot had. */
  readonly variant = input<string>();

  protected readonly preferences = inject(Preferences);
  protected readonly plane = computed(() => findAircraft(this.aircraft()));
  protected readonly edits = inject(Edits);
  /** The checklist as the app came with it, and as it is shown: with the edits made on this device. */
  protected readonly builtIn = computed(() => this.plane()?.checklists.find((one) => one.id === this.checklist()));
  protected readonly shown = computed(() => {
    const builtIn = this.builtIn();
    return builtIn && this.edits.of(this.aircraft(), builtIn);
  });
  protected readonly editing = signal(false);
  /** What the checklist read before each change made since it was opened, for Undo. */
  protected readonly history = linkedSignal<unknown, Checklist[]>({ source: this.builtIn, computation: () => [] });
  protected readonly chosen = computed(() => {
    const plane = this.plane();
    return plane && this.preferences.variant(plane);
  });

  protected change(next: Checklist): void {
    const before = this.shown();
    if (!before) return;
    this.history.update((all) => [...all.slice(-49), before]);
    this.edits.keep(this.aircraft(), this.builtIn()!, next);
  }

  protected undo(): void {
    const before = this.history().at(-1);
    if (!before) return;
    this.history.update((all) => all.slice(0, -1));
    this.edits.keep(this.aircraft(), this.builtIn()!, before);
  }

  constructor() {
    keepScreenAwake();
    const title = inject(Title);
    effect(() => {
      const plane = this.plane();
      const shown = this.shown();
      title.setTitle(plane && shown ? `${plane.name}: ${shown.title} checklist` : 'Checklists');
    });
    effect(() => {
      const plane = this.plane();
      const asked = this.variant();
      if (!plane || !asked || !plane.variants?.some((one) => one.id === asked)) return;
      // The link speaks once, when it is opened: the pilot's own choice afterwards must not be undone by it.
      untracked(() => this.preferences.chooseVariant(plane.id, asked));
    });
  }
}
