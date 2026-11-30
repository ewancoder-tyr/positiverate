import { Component, ElementRef, computed, inject, input, linkedSignal } from '@angular/core';
import { ExamResult, callNumber, clock, neededOf } from './exam';
import { ExamGauge } from './exam-gauge';

/**
 * The answers are folded away until asked for, so someone who wants to sit the exam again sees nothing that gives it away.
 * Needs only the result, so an old sitting reads the same after the exam has changed.
 */
@Component({
  selector: 'app-exam-review',
  imports: [ExamGauge],
  styleUrl: './exam-review.scss',
  template: `
    @let r = result();
    <header class="verdict" [class.passed]="r.passed">
      <app-exam-gauge [percent]="r.percent" [passPercent]="r.passPercent" />
      <div class="call">
        <p class="placard">Exam · Debrief</p>
        <p class="outcome">{{ r.passed ? 'Passed' : 'Not passed' }}</p>
        <p class="score">{{ r.correct }} of {{ r.total }} correct · {{ needed() }} needed</p>
      </div>
    </header>

    <dl class="readouts">
      <div><dt>Score</dt><dd>{{ r.percent }}<small>%</small></dd></div>
      <div><dt>Correct</dt><dd>{{ r.correct }}<small>/{{ r.total }}</small></dd></div>
      @if (r.seconds !== undefined) {
        <div><dt>Time</dt><dd>{{ clock(r.seconds) }}</dd></div>
        <div><dt>Per question</dt><dd>{{ round(r.seconds / r.total) }}<small> s</small></dd></div>
      }
    </dl>

    @if (r.topics.length > 1) {
      <section class="topics">
        <h3 class="placard">By topic</h3>
        <ul>
          @for (t of r.topics; track t.topic) {
            <li [class.full]="t.correct === t.total" [class.none]="t.correct === 0">
              <span class="name">{{ t.topic }}</span>
              <span class="track" aria-hidden="true"><span [style.width.%]="(100 * t.correct) / t.total"></span></span>
              <span class="count">{{ t.correct }}/{{ t.total }}</span>
            </li>
          }
        </ul>
      </section>
    }

    <button type="button" class="reveal" [attr.aria-expanded]="answersShown()" (click)="answersShown.set(!answersShown())">
      {{ answersShown() ? 'Hide the answers' : 'Show the answers' }}
    </button>
    @if (!answersShown()) { <p class="hint">Hidden, so a retake isn’t spoiled.</p> }

    @if (answersShown()) {
    <section class="route">
      <h3 class="placard">Question by question</h3>
      <div class="legs">
        @for (q of r.questions; track q.id; let i = $index) {
          <button type="button" [class.right]="q.correct" [attr.aria-label]="'Question ' + (i + 1) + (q.correct ? ', correct' : ', missed')" (click)="jump(q.id)">{{ number(i + 1) }}</button>
        }
      </div>
      @if (missed() > 0 && missed() < r.total) {
        <label class="only"><input type="checkbox" [checked]="onlyMissed()" (change)="onlyMissed.set(!onlyMissed())" /> Show only the {{ missed() }} missed</label>
      }
    </section>

    <ol class="answers">
      @for (q of r.questions; track q.id; let i = $index) {
        @if (!onlyMissed() || !q.correct) {
          <li class="answer" [class.right]="q.correct" [id]="'exam-a-' + q.id">
            <p class="head">
              <span class="q">Q{{ number(i + 1) }}</span>
              @if (q.topic) { <span>{{ q.topic }}</span> }
              @if (q.seconds !== undefined) { <span>{{ round(q.seconds) }} s</span> }
              <span class="mark">{{ q.correct ? '✓ Correct' : q.answered ? '✗ Missed' : '✗ Not answered' }}</span>
            </p>
            <p class="text">{{ q.text }}</p>
            <ul>
              @for (o of q.options; track o.id) {
                <li [class.correct]="o.correct" [class.wrong]="o.chosen && !o.correct">
                  <span>{{ o.text }}</span>
                  @if (o.chosen || o.correct) {
                    <span class="tag">{{ o.chosen && o.correct ? 'Your answer, correct' : o.chosen ? 'Your answer' : 'Correct answer' }}</span>
                  }
                </li>
              }
            </ul>
            @if (q.why) { <p class="why">{{ q.why }}</p> }
          </li>
        }
      }
    </ol>
    }
  `,
})
export class ExamReview {
  readonly result = input.required<ExamResult>();

  private readonly host: ElementRef<HTMLElement> = inject(ElementRef);
  protected readonly clock = clock;
  protected readonly number = callNumber;
  protected readonly round = Math.round;

  protected readonly needed = computed(() => neededOf(this.result().total, this.result().passPercent));
  protected readonly missed = computed(() => this.result().questions.filter((q) => !q.correct).length);
  // Each result opens with the answers hidden: they would spoil a retake.
  protected readonly answersShown = linkedSignal(() => (this.result(), false));
  protected readonly onlyMissed = linkedSignal(() => (this.result(), false));

  /** A question hidden as not missed is shown again first. */
  protected jump(questionId: string): void {
    this.onlyMissed.set(false);
    setTimeout(() => this.host.nativeElement.querySelector(`#exam-a-${CSS.escape(questionId)}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' }));
  }
}
