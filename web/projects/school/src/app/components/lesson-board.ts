import { DatePipe } from '@angular/common';
import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ControlService } from '../control.service';
import { ProgressService } from '../progress.service';
import { Exercise, SyllabusService } from '../syllabus.service';

@Component({
  selector: 'app-lesson-board',
  styleUrl: './lesson-board.scss',
  imports: [RouterLink, DatePipe],
  template: `
    <div class="board">
      @if (lesson().kind !== 'study') { <h2>Standards</h2> }
      @if (lesson().kind === 'study') {
        <p class="muted small">Nothing is flown or graded here. Mark it done when you have read it and watched it.</p>
      } @else if (lesson().standards.length) {
        <ul class="standards">
          @for (s of lesson().standards; track s) { <li>{{ s }}</li> }
        </ul>
        <p class="muted small">Assessed from the flight recording. Results appear on the debrief.</p>
      } @else if (graded()) {
        <p class="muted small">Assessed from the flight recording. Results appear on the debrief.</p>
      } @else if (lesson().kind === 'effect') {
        <p class="muted small">Observational exercise. No score is assigned beyond the required tasks.</p>
      } @else {
        <p class="muted small">Self-assessed. Mark it done when complete.</p>
      }

      @if (numbers().length) {
        <h2>Numbers</h2>
        <dl class="targets">
          @for (n of numbers(); track n.id) {
            <div><dt>{{ n.label }}</dt><dd class="mono">{{ n.value }}</dd></div>
          }
        </dl>
      }

      <button type="button" class="primary" [class.is-done]="done()" [disabled]="control.readOnly()" (click)="progress.toggle(lesson().id)">
        {{ done() ? '✓ Done' : 'Mark as done' }}
      </button>
      @if (done()) {
        @if (next(); as n) {
          <a class="primary next-ex" [routerLink]="['/exercises', n.id]">Next: <span class="mono">{{ n.code }}</span> {{ n.title }} →</a>
        } @else {
          <a class="primary next-ex" routerLink="/plan">Last one done. Back to the flight plan →</a>
        }
      }
      @if (progress.doneAt(lesson().id); as at) {
        <p class="muted small center">Logged {{ at | date: 'mediumDate' }}. Select again to undo.</p>
      } @else {
        <p class="muted small center">{{ flown() ? 'Complete in the simulator, then log it here.' : 'Log it here when complete.' }}</p>
      }
    </div>
  `,
})
export class LessonBoard {
  readonly lesson = input.required<Exercise>();
  readonly next = input<Exercise>();
  /** Whether the lesson has an exercise the school grades from the recording. */
  readonly graded = input(false);

  protected readonly progress = inject(ProgressService);
  private readonly syllabus = inject(SyllabusService);
  protected readonly control = inject(ControlService);

  protected readonly done = computed(() => this.progress.isDone(this.lesson().id));
  protected readonly flown = computed(() => this.lesson().kind === 'effect' || this.lesson().kind === 'maneuver');
  protected readonly numbers = computed(() => this.syllabus.figures(this.lesson().targets));
}
