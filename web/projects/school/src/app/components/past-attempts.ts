import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService, AttemptSummary } from '../api.service';
import { DebriefLessons } from '../debrief-lessons.service';
import { acceptedMark, passedLabel } from '../format';

@Component({
  selector: 'app-past-attempts',
  imports: [RouterLink, DatePipe],
  template: `
    @if (past().length) {
      <ul class="past">
        @for (a of past(); track a.id) {
          <li>
            <a [routerLink]="['/attempts', a.id]">
              <span class="when">{{ a.startedAt | date: 'd MMM, HH:mm' }}</span>
              <span class="mono muted">{{ a.score.toFixed(0) }}@if (a.tries > 1) { <span class="small"> · {{ a.tries }} tries</span> }</span>
              <span class="result" [class.pass]="a.passed && !a.noted" [class.noted]="a.passed && a.noted" [class.some]="!a.passed && partIds().length > 0">{{ partIds().length ? partsLabel(a) : passedLabel(a.passed, a.noted) }}@if ((a.level ?? 1) > 1) { <span class="small"> · level {{ a.level }}</span> }@if (a.captain) { <span class="small"> · Captain</span> }@if (a.waivedCount) { <span class="small accepted-mark"> {{ acceptedMark(a.waivedCount) }}</span> }</span>
              <span class="open">Debrief <span aria-hidden="true">→</span></span>
            </a>
          </li>
        }
      </ul>
    } @else if (loaded()) {
      <p class="muted">No recordings yet.</p>
    }
  `,
  styleUrl: './past-attempts.scss',
})
export class PastAttempts {
  readonly exerciseId = input.required<string>();
  /** The ids of the parts the exercise is flown in, when more than one: a recording then says which of them it passed. */
  readonly partIds = input<string[]>([]);

  private readonly api = inject(ApiService);
  private readonly lessons = inject(DebriefLessons);
  protected readonly past = signal<AttemptSummary[]>([]);
  protected readonly loaded = signal(false);
  protected readonly passedLabel = passedLabel;
  protected readonly acceptedMark = acceptedMark;

  /** "Parts 2, 3 of 5": what a recording of an exercise in parts holds. It passes the lesson only when it holds them all. */
  protected partsLabel(a: AttemptSummary): string {
    if (a.passed) return '✓ Passed, all parts';
    const numbers = a.partsPassed.map((id) => this.partIds().indexOf(id) + 1).filter((n) => n > 0).sort((x, y) => x - y);
    return numbers.length ? `${numbers.length === 1 ? 'Part' : 'Parts'} ${numbers.join(', ')} of ${this.partIds().length}` : 'No part passed';
  }

  constructor() {
    effect(() => {
      const exerciseId = this.exerciseId();
      this.api.attempts(exerciseId).then((past) => {
        // So a debrief opened from here has its trail and tabs at once.
        for (const a of past) this.lessons.remember(a.id, exerciseId);
        this.past.set(past);
      }, () => this.past.set([])).finally(() => this.loaded.set(true));
    });
  }
}
