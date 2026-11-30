import { Component, computed, inject, signal } from '@angular/core';
import { ChecklistBoard } from '../checklists';
import { SyllabusService } from '../syllabus.service';

@Component({
  selector: 'app-checklists',
  imports: [ChecklistBoard],
  styleUrl: './checklists.page.scss',
  template: `
    @if (set(); as s) {
    <header class="page-head no-print">
      <h1>{{ lists!.title }}</h1>
      <p class="lede">{{ lists!.lede }}</p>
      <div class="print-row">
        @if (lists!.sets.length > 1) {
          <div class="seg" role="group" aria-label="Checklist detail">
            @for (v of lists!.sets; track v.id) {
              <button type="button" [class.on]="s.id === v.id" [attr.aria-pressed]="s.id === v.id" (click)="chosen.set(v.id)">{{ v.label }}</button>
            }
          </div>
        }
        <button type="button" class="primary" (click)="print()">Print or save as PDF</button>
      </div>
      <p class="muted small panel-note">
        {{ s.summary }}
        Rows that differ between panels show both. Click a line to mark it as checked.
      </p>
    </header>

    <div class="sheet" [class.full]="s.detailed">
      <h1 class="print-only">{{ aircraft }} checklists: {{ s.label.toLowerCase() }}</h1>
      @if (s.rules?.length) {
        <ul class="plain check-rules">@for (r of s.rules; track r) { <li>{{ r }}</li> }</ul>
      }
      <app-checklist-board [set]="s" [detailed]="!!s.detailed" />
      @if (s.source) { <p class="check-source">{{ s.source }}</p> }
    </div>
    } @else {
      <p class="empty">Unable: this course has no checklists.</p>
    }
  `,
})
export class ChecklistsPage {
  private readonly syllabus = inject(SyllabusService);
  protected readonly lists = this.syllabus.checklists;
  protected readonly aircraft = this.syllabus.aircraftName;
  /** Null until the student chooses: the first set is shown. */
  protected readonly chosen = signal<string | null>(null);
  protected readonly set = computed(() => this.lists?.sets.find((s) => s.id === this.chosen()) ?? this.lists?.sets[0]);

  protected print(): void {
    const id = 'print-page-size';
    document.getElementById(id)?.remove();
    const style = document.createElement('style');
    style.id = id;
    style.textContent = '@page { size: A4 portrait; margin: 8mm; }';
    document.head.appendChild(style);
    window.print();
  }
}
