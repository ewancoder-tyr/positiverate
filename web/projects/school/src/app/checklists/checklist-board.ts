import { Component, computed, inject, input, signal } from '@angular/core';
import { ChecklistSet, differs } from './checklist';
import { ChecklistMarks } from './checklist-marks';

@Component({
  selector: 'app-checklist-board',
  styleUrl: './checklist-board.scss',
  template: `
    <div class="lists" [class.detailed]="detailed()">
      @for (section of set().sections; track section.title; let s = $index) {
        <section class="check-section">
          <h2>{{ section.title }}</h2>
          <div class="check-grid">
            @for (list of section.lists; track list.title; let l = $index) {
              @let listKey = setKey() + s + '.' + l + '.';
              @let checked = marks.count(listKey);
              @let complete = checked === list.items.length;
              @let folded = complete && !opened().has(listKey);
              <article class="check-list" [class.complete]="complete" [class.folded]="folded">
                <div class="list-head">
                  <h3>
                    @if (complete) {
                      <button type="button" class="fold screen-only" [attr.aria-expanded]="!folded" (click)="open(listKey, folded)">{{ list.title }}</button>
                      <span class="print-title">{{ list.title }}</span>
                    } @else {
                      {{ list.title }}
                    }
                  </h3>
                  @if (checked) {
                    <span class="progress screen-only">{{ checked }}/{{ list.items.length }}</span>
                    <button type="button" class="reset screen-only" [attr.aria-label]="'Reset ' + list.title" (click)="marks.clear(listKey); open(listKey, false)">Reset</button>
                  }
                </div>
                @if (list.why) { <p class="when screen-only">{{ list.why }}</p> }
                @if (list.when) { <p class="when">{{ list.when }}</p> }
                <ul class="items">
                  @for (row of list.items; track $index) {
                    @let key = listKey + $index;
                    <li>
                      <button type="button" class="item" role="checkbox" [attr.aria-checked]="marks.has(key)" [class.done]="marks.has(key)" (click)="marks.toggle(key); open(listKey, false)">
                        @if (differs(row)) {
                          <span class="line two"><span><span class="tag">G1000</span> {{ row.item }}</span><span class="action">{{ row.action }}</span></span>
                          <span class="line two steam"><span><span class="tag">Steam</span> {{ row.steamItem ?? row.item }}</span><span class="action" [class.nf]="row.steam === 'Not fitted'">{{ row.steam ?? row.action }}</span></span>
                        } @else {
                          <span class="line"><span>{{ row.item }}</span><span class="action">{{ row.action }}</span></span>
                        }
                        @if (row.how) { <span class="how">{{ row.how }}</span> }
                        @if (row.note) { <span class="how note">{{ row.note }}</span> }
                      </button>
                    </li>
                  }
                </ul>
              </article>
            }
          </div>
        </section>
      }
      @if (marks.count(setKey()); as all) {
        <div class="tally screen-only">
          <span>{{ all }} of {{ total() }} checked</span>
          <button type="button" class="clear" (click)="marks.clear(setKey()); opened.set(none)">Clear all</button>
        </div>
      }
    </div>
  `,
})
export class ChecklistBoard {
  readonly set = input.required<ChecklistSet>();
  /** Two wide columns, for lists whose lines carry how and why. */
  readonly detailed = input(false);

  protected readonly marks = inject(ChecklistMarks);
  protected readonly differs = differs;
  protected readonly none: ReadonlySet<string> = new Set();
  /** Complete lists the pilot has opened again. Any change to a list's marks removes it, so completing it folds it again. */
  protected readonly opened = signal(this.none);

  protected open(listKey: string, open: boolean): void {
    const next = new Set(this.opened());
    if (open) next.add(listKey);
    else next.delete(listKey);
    this.opened.set(next);
  }
  protected readonly setKey = computed(() => `${this.set().id}:`);
  protected readonly total = computed(() => this.set().sections.reduce((n, s) => n + s.lists.reduce((m, l) => m + l.items.length, 0), 0));
}
