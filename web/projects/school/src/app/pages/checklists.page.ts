import { Component, computed, inject, signal } from '@angular/core';
import { ChecklistBoard, detailed } from '../checklists';
import { SettingsService } from '../settings.service';
import { SyllabusService } from '../syllabus.service';

const VARIANT = 'checklists.variant';

@Component({
  selector: 'app-checklists',
  imports: [ChecklistBoard],
  styleUrl: './checklists.page.scss',
  template: `
    @if (checklist(); as c) {
    <header class="page-head no-print">
      <h1>{{ lists!.title }}</h1>
      <p class="lede">{{ lists!.lede }}</p>
      <div class="print-row">
        @if (lists!.checklists.length > 1) {
          <div class="seg" role="group" aria-label="Checklist">
            @for (one of lists!.checklists; track one.id) {
              <button type="button" [class.on]="c.id === one.id" [attr.aria-pressed]="c.id === one.id" (click)="chosen.set(one.id)">{{ one.title }}</button>
            }
          </div>
        }
        @if (variants.length > 1) {
          <div class="seg" role="group" aria-label="Aircraft variant">
            @for (one of variants; track one.id) {
              <button type="button" [class.on]="variant() === one.id" [attr.aria-pressed]="variant() === one.id" (click)="choose(one.id)">{{ one.label }}</button>
            }
          </div>
        }
        <button type="button" class="primary" (click)="print()">Print or save as PDF</button>
      </div>
      <p class="muted small panel-note">{{ c.summary }} Click a line to mark it as checked.</p>
    </header>

    <div class="sheet" [class.full]="detailed()">
      <h1 class="print-only">{{ aircraft }} checklists: {{ c.title.toLowerCase() }}@if (variantLabel(); as label) { ({{ label }}) }</h1>
      @if (c.rules?.length) {
        <ul class="plain check-rules">@for (r of c.rules; track r) { <li>{{ r }}</li> }</ul>
      }
      <app-checklist-board [checklist]="c" [variant]="variant()" />
      @if (c.source) { <p class="check-source">{{ c.source }}</p> }
    </div>
    } @else {
      <p class="empty">Unable: this course has no checklists.</p>
    }
  `,
})
export class ChecklistsPage {
  private readonly syllabus = inject(SyllabusService);
  private readonly settings = inject(SettingsService);
  protected readonly lists = this.syllabus.checklists;
  protected readonly aircraft = this.syllabus.aircraftName;
  protected readonly variants = this.lists?.variants ?? [];
  /** Null until the student chooses: the first checklist is shown. */
  protected readonly chosen = signal<string | null>(null);
  protected readonly checklist = computed(() => this.lists?.checklists.find((c) => c.id === this.chosen()) ?? this.lists?.checklists[0]);
  protected readonly detailed = computed(() => !!this.checklist() && detailed(this.checklist()!));
  /** The student's aircraft, remembered on this device. The first variant until they choose. */
  protected readonly variant = signal(this.variants.find((v) => v.id === this.settings.text(VARIANT))?.id ?? this.variants[0]?.id);
  protected readonly variantLabel = computed(() => this.variants.find((v) => v.id === this.variant())?.label);

  protected choose(variant: string): void {
    this.variant.set(variant);
    this.settings.save(VARIANT, variant);
  }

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
