import { DatePipe } from '@angular/common';
import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { AuthoringApi } from './authoring-api';
import { HostRecording, Regraded } from './contracts';

/**
 * Grades one of the author's recordings again with the exercise as it is saved in the course being worked on.
 * Nothing is stored: the recording keeps its grade.
 */
@Component({
  selector: 'app-regrade',
  styleUrl: './regrade.scss',
  imports: [DatePipe],
  template: `
    @if (recordings(); as all) {
      @if (all.length) {
        <div class="choose">
          <select aria-label="Recording" (change)="chosen.set($any($event.target).value)">
            @for (r of all; track r.id) {
              <option [value]="r.id" [selected]="r.id === chosen()">{{ r.at | date: 'd MMM y, HH:mm' }} · {{ r.score.toFixed(0) }} · {{ r.passed ? 'passed' : 'not passed' }}@if (r.courseId !== draftId()) { · flown in {{ r.courseId }} }</option>
            }
          </select>
          <button type="button" class="ghost" [disabled]="busy() || unsaved()" (click)="grade()">{{ busy() ? 'Grading…' : 'Grade it with this exercise' }}</button>
        </div>
        @if (unsaved()) { <p class="muted small">Save first: the recording is graded with the exercise as it is saved.</p> }
      } @else {
        <p class="muted small">No recording of this exercise yet. Try the course in the school and fly it, or fly the course it was copied from.</p>
      }
    }
    @if (problem(); as p) { <p class="problem" role="alert">{{ p }}</p> }
    @if (result(); as r) {
      <p class="verdict">
        <b>{{ r.passedNow ? 'Passed' : 'Not passed' }}, {{ r.scoreNow.toFixed(0) }}</b>
        @if (r.scoreBefore !== undefined) { <span class="muted"> · it was {{ r.passedBefore ? 'passed' : 'not passed' }}, {{ r.scoreBefore.toFixed(0) }}</span> }
      </p>
      <div class="scroll">
        <table>
          <thead>
            <tr><th>Check</th><th>Now allows</th><th>Flown</th><th>Now</th><th>Before</th></tr>
          </thead>
          <tbody>
            @for (c of r.checks; track c.taskId + '/' + c.checkId) {
              <tr [class.changed]="c.statusBefore !== c.statusNow">
                <td>{{ c.label }}</td>
                <td class="mono small">{{ c.expectedNow }}</td>
                <td class="mono small">{{ c.actualNow }}</td>
                <td [class]="c.statusNow">{{ word(c.statusNow) }}</td>
                <td class="muted">{{ c.statusBefore ? word(c.statusBefore) : 'new' }}</td>
              </tr>
            }
          </tbody>
        </table>
      </div>
      <p class="muted small">The recording keeps the grade it has. This is how it would be graded.</p>
    }
  `,
})
export class Regrade {
  readonly draftId = input.required<string>();
  readonly exerciseId = input.required<string>();
  /** Grading uses the saved exercise, so unsaved changes block it. */
  readonly unsaved = input(false);

  private readonly api = inject(AuthoringApi);
  protected readonly recordings = signal<HostRecording[] | null>(null);
  protected readonly chosen = signal<string | null>(null);
  protected readonly result = signal<Regraded | null>(null);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);

  constructor() {
    effect(() => {
      const [draft, exercise] = [this.draftId(), this.exerciseId()];
      untracked(() => void this.read(draft, exercise));
    });
  }

  private async read(draft: string, exercise: string): Promise<void> {
    try {
      const recordings = await this.api.recordings(draft, exercise);
      this.recordings.set(recordings);
      this.chosen.set(recordings[0]?.id ?? null);
    } catch (e) {
      this.problem.set((e as Error).message);
    }
  }

  protected async grade(): Promise<void> {
    const recording = this.chosen();
    if (!recording) return;

    this.busy.set(true);
    this.problem.set(null);
    try {
      this.result.set(await this.api.regrade(this.draftId(), this.exerciseId(), recording));
    } catch (e) {
      this.result.set(null);
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }

  protected word(status: string): string {
    return status === 'pass' ? 'Pass' : status === 'fail' ? 'Fail' : status === 'manual' ? 'By hand' : 'Not checked';
  }
}
