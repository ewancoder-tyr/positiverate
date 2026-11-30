import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { ApiService } from '../api.service';
import { ExamStanding, SittingDetail } from '../api/contracts';
import { ControlService } from '../control.service';
import { ExamAnswers, ExamLog, ExamReview, ExamRunner } from '../exams';
import { ProgressService } from '../progress.service';
import { RequestState } from '../request-state';
import { LoadingFlight } from './loading-flight';

/**
 * Until the exam is passed it is the paper to sit. After that it is one line with the best sitting, a retake, and the log of sittings.
 * The server marks the lesson done on a pass, so this only reads the progress again.
 */
@Component({
  selector: 'app-stage-exam',
  imports: [DatePipe, ExamLog, ExamRunner, ExamReview, LoadingFlight],
  styleUrl: './stage-exam.scss',
  template: `
    @if (standing(); as s) {
      @if (shown(); as sitting) {
        <section class="sat">
          <!-- Above the answers: there can be a long way down to their end. -->
          <div class="actions">
            @if (!sitting.result.passed) { <button type="button" class="primary" [disabled]="control.readOnly()" (click)="retake()">Take the exam again</button> }
            @if (reached() || s.passed) { <button type="button" class="ghost" (click)="shown.set(null)">Close the answers</button> }
          </div>
          <app-exam-review [result]="sitting.result" />
        </section>
      } @else if (reached() && !sitting()) {
        <p class="passed-line">
          @if (best(); as b) {
            <span class="ok">✓ Exam passed</span>
            <span class="mono">{{ b.correct }}/{{ b.total }} · {{ b.percent }}%</span>
            <span class="muted">{{ b.takenAt | date: 'mediumDate' }}</span>
          } @else {
            <span class="muted">Exam not taken.</span>
          }
          <button type="button" class="link" [disabled]="control.readOnly()" (click)="retake()">{{ best() ? 'Take it again' : 'Take the exam' }}</button>
        </p>
        @if (requests.error(); as problem) { <p class="problem">{{ problem }}</p> }
        @if (s.sittings.length) { <app-exam-log [sittings]="s.sittings" [busy]="requests.busy()" (opened)="review($event)" /> }
      } @else {
        @if (control.readOnly()) { <p class="muted">This device is read-only: take control to sit the exam.</p> }
        <app-exam-runner [paper]="paper()!" [intro]="!sitting()" [busy]="requests.busy() || control.readOnly()" [error]="requests.error()" (handedIn)="handIn($event)" />
        @if (s.sittings.length && !sitting()) { <app-exam-log class="earlier" [sittings]="s.sittings" [busy]="requests.busy()" (opened)="review($event)" /> }
      }
    } @else if (problem(); as p) {
      <p class="problem">{{ p }}</p>
    } @else {
      <app-loading-flight label="Standby, fetching the exam." />
    }
  `,
})
export class StageExam {
  readonly examId = input.required<string>();
  /** The stage is already complete: the exam folds down to a line, and sitting it again is the student's choice. */
  readonly reached = input(false);

  private readonly api = inject(ApiService);
  private readonly progress = inject(ProgressService);
  protected readonly control = inject(ControlService);
  protected readonly requests = new RequestState();

  protected readonly standing = signal<ExamStanding | null>(null);
  protected readonly problem = signal<string | null>(null);
  /** The sitting whose answers are on show: the one just handed in, or an earlier one asked for. */
  protected readonly shown = signal<SittingDetail | null>(null);
  /** The student asked for the paper again: after a sitting that didn't pass, or to sit an exam they have passed. */
  protected readonly sitting = signal(false);
  /** Counts the retakes, so each one is a new paper to the runner and starts from its first question. */
  private readonly retakes = signal(0);

  protected readonly paper = computed(() => (this.retakes(), this.standing() && { ...this.standing()!.paper }));
  /** The passed sitting with the largest share of correct answers: an exam's number of questions may have changed between sittings. */
  protected readonly best = computed(() => this.standing()?.sittings.filter((s) => s.passed).sort((a, b) => b.correct * a.total - a.correct * b.total)[0]);

  constructor() {
    effect(() => {
      const id = this.examId();
      untracked(() => void this.load(id));
    });
  }

  protected async handIn(answers: ExamAnswers): Promise<void> {
    await this.requests.run(async () => {
      const sitting = await this.api.sitExam(this.examId(), answers);
      this.sitting.set(false);
      this.shown.set(sitting);
      await this.load(this.examId());
      if (sitting.result.passed) await this.progress.reload();
    });
  }

  protected review(sittingId: string): Promise<boolean> {
    return this.requests.run(async () => this.shown.set(await this.api.examSitting(sittingId)));
  }

  protected retake(): void {
    this.requests.error.set(null);
    this.shown.set(null);
    this.sitting.set(true);
    this.retakes.update((n) => n + 1);
  }

  private async load(examId: string): Promise<void> {
    try {
      this.standing.set(await this.api.exam(examId));
      this.problem.set(null);
    } catch (e) {
      if (!this.standing()) this.problem.set((e as Error).message);
    }
  }
}
