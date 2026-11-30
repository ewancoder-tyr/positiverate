import { Component, computed, input, linkedSignal, output } from '@angular/core';
import { ExamAnswers, ExamPaper, callNumber, neededToPass } from './exam';
import { answersOf, beginSitting, choose, isAnswered } from './exam-sitting';

const LETTERS = 'ABCDEFGH';

/**
 * Grades nothing and sends nothing: the host has the answers graded and shows the result.
 * Keeps the time each question was on show, which goes out with the answers. No clock is shown: nothing is timed against.
 * Keys: a letter or its number chooses, Enter goes on, the left arrow goes back.
 */
@Component({
  selector: 'app-exam-runner',
  styleUrl: './exam-runner.scss',
  host: { '(document:keydown)': 'key($event)' },
  template: `
    @let s = sitting();
    @if (!started()) {
      <section class="brief">
        <p class="placard">Exam · Briefing</p>
        <h2>{{ paper().title }}</h2>
        @if (paper().intro; as intro) { <p class="lede">{{ intro }}</p> }
        <dl class="readouts">
          <div><dt>Questions</dt><dd>{{ s.questions.length }}</dd></div>
          <div><dt>To pass</dt><dd>{{ needed() }} <small>{{ paper().passPercent }}%</small></dd></div>
          <div><dt>Time limit</dt><dd>None</dd></div>
        </dl>
        <button type="button" class="go" (click)="start()">Start the exam</button>
        <p class="keys" aria-hidden="true"><kbd>A</kbd>–<kbd>D</kbd> choose · <kbd>Enter</kbd> next · <kbd>←</kbd> back</p>
      </section>
    } @else {
      @let q = s.questions[index()];
      @let last = index() === s.questions.length - 1;
      <section class="question">
        <header class="strip">
          <span class="count">Q <b>{{ number(index() + 1) }}</b>/{{ number(s.questions.length) }}</span>
          @if (q.topic) { <span class="topic">{{ q.topic }}</span> }
        </header>
        <ol class="legs" aria-hidden="true">
          @for (leg of s.questions; track leg.id; let i = $index) {
            <li [class.flown]="(s.chosen[leg.id] ?? []).length > 0" [class.here]="i === index()"></li>
          }
        </ol>
        <h2 [id]="'exam-q-' + q.id">{{ q.text }}</h2>
        <ul class="options" [attr.role]="q.multiple ? 'group' : 'radiogroup'" [attr.aria-labelledby]="'exam-q-' + q.id">
          @for (o of q.options; track o.id; let i = $index) {
            @let on = (s.chosen[q.id] ?? []).includes(o.id);
            <li>
              <button type="button" class="option" [class.chosen]="on" [attr.role]="q.multiple ? 'checkbox' : 'radio'" [attr.aria-checked]="on" (click)="pick(o.id)">
                <span class="letter" aria-hidden="true">{{ letters[i] }}</span><span>{{ o.text }}</span>
              </button>
            </li>
          }
        </ul>
        @if (error(); as problem) { <p class="problem" role="alert">{{ problem }}</p> }
        <div class="nav">
          <button type="button" class="back" [disabled]="index() === 0" (click)="go(-1)">Back</button>
          @if (last) {
            <button type="button" class="go" [disabled]="!answered() || busy()" (click)="handIn()">Hand in</button>
          } @else {
            <button type="button" class="go" [disabled]="!answered()" (click)="go(1)">Next</button>
          }
        </div>
      </section>
    }
  `,
})
export class ExamRunner {
  readonly paper = input.required<ExamPaper>();
  /** New order of questions and options at every sitting. Off, they keep the paper's order. */
  readonly shuffle = input(true);
  /** Open on the briefing. Off, the first question comes at once, as for a retake. */
  readonly intro = input(true);
  /** The answers are being graded: Hand in waits. */
  readonly busy = input(false);
  /** Why handing in failed. The candidate can hand in again. */
  readonly error = input<string | null>(null);
  readonly handedIn = output<ExamAnswers>();

  // A new paper is a new sitting, from its first question.
  protected readonly sitting = linkedSignal(() => beginSitting(this.paper(), this.shuffle() ? Math.random : undefined));
  protected readonly started = linkedSignal(() => (this.paper(), !this.intro()));
  protected readonly index = linkedSignal(() => (this.paper(), 0));
  protected readonly needed = computed(() => neededToPass(this.paper()));
  protected readonly answered = computed(() => isAnswered(this.sitting(), this.sitting().questions[this.index()]));
  protected readonly letters = LETTERS;
  protected readonly number = callNumber;

  /** The seconds each question has been on show, and when the one on show came up. */
  private seconds: Record<string, number> = {};
  private since = Date.now();
  private timed: ExamPaper | null = null;

  protected start(): void {
    this.started.set(true);
    this.since = Date.now();
  }

  protected pick(optionId: string): void {
    this.sitting.update((s) => choose(s, s.questions[this.index()], optionId));
  }

  protected go(step: number): void {
    this.keepTime();
    this.index.update((i) => i + step);
  }

  protected handIn(): void {
    this.keepTime();
    this.handedIn.emit(answersOf(this.sitting(), { ...this.seconds }));
  }

  protected key(event: KeyboardEvent): void {
    const typing = event.target instanceof HTMLElement && ['INPUT', 'TEXTAREA', 'SELECT'].includes(event.target.tagName);
    if (!this.started() || typing || event.ctrlKey || event.metaKey || event.altKey) return;

    const s = this.sitting();
    const options = s.questions[this.index()].options;
    const letter = LETTERS.indexOf(event.key.toUpperCase());
    const at = letter >= 0 ? letter : Number(event.key) - 1;
    if (event.key.length === 1 && at >= 0 && at < options.length) this.pick(options[at].id);
    else if (event.key === 'ArrowLeft' && this.index() > 0) this.go(-1);
    else if (event.key === 'Enter' && this.answered() && !(event.target instanceof HTMLButtonElement)) {
      if (this.index() < s.questions.length - 1) this.go(1);
      else if (!this.busy()) this.handIn();
    } else return;
    event.preventDefault();
  }

  /** Adds the time since the question on show came up. A new paper starts the times again. */
  private keepTime(): void {
    if (this.timed !== this.paper()) {
      this.timed = this.paper();
      this.seconds = {};
      if (!this.intro()) this.since = this.since || Date.now();
    }
    const id = this.sitting().questions[this.index()].id;
    const now = Date.now();
    this.seconds[id] = (this.seconds[id] ?? 0) + (now - this.since) / 1000;
    this.since = now;
  }
}
