import { Component, computed, inject, input, signal } from '@angular/core';
import { Checklist, detailed, lines } from './checklist';
import { ChecklistMarks } from './checklist-marks';

@Component({
  selector: 'app-checklist-board',
  styleUrl: './checklist-board.scss',
  template: `
    <div class="lists" [class.detailed]="detailed()">
      @for (group of groups(); track group.id) {
        <section class="check-section">
          <h2>{{ group.title }}</h2>
          <div class="check-grid">
            @for (list of group.lists; track list.id) {
              @let checked = count(list.lines);
              @let complete = checked === list.lines.length;
              @let folded = complete && !opened().has(list.key);
              <article class="check-list" [class.complete]="complete" [class.folded]="folded">
                <div class="list-head">
                  <h3>
                    @if (complete) {
                      <button type="button" class="fold screen-only" [attr.aria-expanded]="!folded" (click)="open(list.key, folded)">{{ list.title }}</button>
                      <span class="print-title">{{ list.title }}</span>
                    } @else {
                      {{ list.title }}
                    }
                  </h3>
                  @if (checked) {
                    <span class="progress screen-only">{{ checked }}/{{ list.lines.length }}</span>
                    <button type="button" class="reset screen-only" [attr.aria-label]="'Reset ' + list.title" (click)="marks.clear(list.key); open(list.key, false)">Reset</button>
                  }
                </div>
                @if (list.why) { <p class="when screen-only">{{ list.why }}</p> }
                @if (list.when) { <p class="when">{{ list.when }}</p> }
                <ul class="items">
                  @for (line of list.lines; track line.key) {
                    <li>
                      <button type="button" class="item" role="checkbox" [attr.aria-checked]="marks.has(line.key)" [class.done]="marks.has(line.key)" (click)="marks.toggle(line.key); open(list.key, false)">
                        <span class="line"><span>{{ line.item }}</span><span class="action">{{ line.action }}</span></span>
                        @if (line.detail) { <span class="how">{{ line.detail }}</span> }
                        @if (line.note) { <span class="how note">{{ line.note }}</span> }
                      </button>
                    </li>
                  }
                </ul>
              </article>
            }
          </div>
        </section>
      }
      @if (count(all()); as marked) {
        <div class="tally screen-only">
          <span>{{ marked }} of {{ all().length }} checked</span>
          <button type="button" class="clear" (click)="marks.clear(checklist().id + '/'); opened.set(none)">Clear all</button>
        </div>
      }
    </div>
  `,
})
export class ChecklistBoard {
  readonly checklist = input.required<Checklist>();
  /** The fit of the aircraft whose wording is shown. Without one, every line reads as written. */
  readonly variant = input<string>();

  protected readonly marks = inject(ChecklistMarks);
  protected readonly none: ReadonlySet<string> = new Set();
  /** Complete lists the pilot has opened again. Any change to a list's marks removes it, so completing it folds it again. */
  protected readonly opened = signal(this.none);
  protected readonly detailed = computed(() => detailed(this.checklist()));

  /** What this variant has: a list with no line on it, or a group with no such list, is not shown. */
  protected readonly groups = computed(() =>
    this.checklist().groups
      .map((group) => ({
        id: group.id,
        title: group.title,
        lists: group.lists
          .map((list) => {
            const key = `${this.checklist().id}/${list.id}/`;
            return { key, title: list.title, when: list.when, why: list.why, id: list.id, lines: lines(list, key, this.variant()) };
          })
          .filter((list) => list.lines.length > 0),
      }))
      .filter((group) => group.lists.length > 0),
  );
  protected readonly all = computed(() => this.groups().flatMap((group) => group.lists.flatMap((list) => list.lines)));

  /** Only lines this variant has are counted: a mark made on another variant's line stays out. */
  protected count(of: readonly { key: string }[]): number {
    return of.filter((line) => this.marks.has(line.key)).length;
  }

  protected open(listKey: string, open: boolean): void {
    const next = new Set(this.opened());
    if (open) next.add(listKey);
    else next.delete(listKey);
    this.opened.set(next);
  }
}
