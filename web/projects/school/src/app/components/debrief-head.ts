import { DatePipe } from '@angular/common';
import { Component, computed, inject, input, output } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ApiService, AttemptDetail, ExerciseSpec } from '../api.service';
import { ControlService } from '../control.service';
import { acceptedMark, hasNotes, passedLabel } from '../format';
import { LiveService } from '../live.service';
import { LEVELS } from '../mastery';
import { PartsProgressService } from '../parts-progress.service';
import { ProgressService } from '../progress.service';
import { RecordingService } from '../recording.service';
import { RequestState } from '../request-state';
import { Exercise, SyllabusService } from '../syllabus.service';
import { LevelBadge } from './level-badge';
import { inParts, partsOf } from './parts';

/** Each action here leaves the page or asks it to load the recording again. */
@Component({
  selector: 'app-debrief-head',
  styleUrl: './debrief-head.scss',
  imports: [RouterLink, DatePipe, LevelBadge],
  template: `
    @let a = attempt();
    <header class="page-head">
      <p class="eyebrow">Debrief · {{ a.startedAt | date: 'd MMM y, HH:mm' }}@if ((a.sittings ?? 1) > 1) { · continued, {{ a.sittings }} sittings }</p>
      <h1>{{ title() }}</h1>
      @if (a.status === 'finished') {
        @if (flownAt() > 1) { <app-level-badge [level]="flownAt()" [optional]="false" /> }
        @if (climbedTo(); as c) { <p class="muted small">Climbed to level {{ c }}, {{ titleOf(c) }}, after a pass.</p> }
        <p class="verdict" [class.pass]="a.summary?.passed && !noted()" [class.noted]="a.summary?.passed && noted()" [class.some]="split() && !a.summary?.passed && !!a.summary?.partsPassed?.length">{{ verdict() }}@if (acceptedMark(a.summary?.waivedCount); as m) { <span class="accepted-mark">{{ m }}</span>} <span class="score mono">{{ a.grade?.score?.toFixed(0) }}/100</span>@if (tries() > 1 && !split()) { <span class="muted small"> best of {{ tries() }} tries</span> }</p>
        @if (split()) { <p class="muted small">Each part is graded on its best try. The lesson is passed by one recording in which every part is passed.</p> }
        @if (left().length) {
          <p class="left">Still to pass in this recording: @for (p of left(); track p.id; let last = $last) {<b>{{ p.title }}</b>{{ last ? '' : ', ' }}}.
            Continue it whenever you like, today or another day: what it holds stays.@if (!canContinue()) { X-Plane must be connected, with no other recording running. }
          </p>
        }
        @if (a.summary?.waivedCount; as n) {
          <p class="muted small">You accepted {{ n }} failed {{ n === 1 ? 'item' : 'items' }}. The assessed result was {{ a.grade?.passed ? 'passed' : 'not passed' }}, and accepted items don’t change the score.</p>
        }
      } @else {
        <p class="verdict">This recording never finished.</p>
      }
      <div class="debrief-actions">
        @if (a.summary?.passed && next(); as n) {
          <a class="primary" [routerLink]="['/exercises', n.id]">Next: <span class="mono">{{ n.code }}</span> {{ n.title }} →</a>
          <button type="button" class="ghost" [disabled]="control.readOnly()" (click)="retry()">Retry</button>
        } @else {
          @if (left().length) {
            <button type="button" class="primary" [disabled]="control.readOnly() || !canContinue()" (click)="continueRecording()">Continue this recording: {{ left()[0].title }}</button>
            <button type="button" class="ghost" [disabled]="control.readOnly()" (click)="retry()">New recording</button>
          } @else {
            <button type="button" class="primary" [disabled]="control.readOnly()" (click)="retry()">Retry</button>
          }
          @if (next(); as n) { <a class="ghost" [routerLink]="['/exercises', n.id]">Next: <span class="mono">{{ n.code }}</span> {{ n.title }} →</a> }
        }
        <a class="ghost" [routerLink]="['/exercises', lesson()]">Back to the exercise</a>
        @if (a.telemetryKept !== false) { <button type="button" class="ghost" [disabled]="control.readOnly()" (click)="regrade()">Reassess with current profile</button> }
        <button type="button" class="ghost delete" [disabled]="control.readOnly() || requests.busy()" (click)="remove()">Delete this recording</button>
      </div>
      @if (requests.error() ?? problem(); as e) { <p class="problem small">{{ e }}</p> }
    </header>
  `,
})
export class DebriefHead {
  readonly attempt = input.required<AttemptDetail>();
  /** Missing for a recording of an exercise the course no longer has. */
  readonly spec = input<ExerciseSpec>();
  readonly title = input.required<string>();
  /** The next lesson, when the student may open it. */
  readonly next = input<Exercise>();
  /** How many tries the debrief lists. */
  readonly tries = input(1);
  /** Why a request of the page itself failed, such as a mark that was not taken. */
  readonly problem = input<string | null>(null);
  /** The recording was graded again: the page loads it anew. */
  readonly regraded = output();

  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly live = inject(LiveService);
  private readonly progress = inject(ProgressService);
  private readonly recordings = inject(RecordingService);
  private readonly partsProgress = inject(PartsProgressService);
  private readonly syllabus = inject(SyllabusService);
  /** The lesson this recording's exercise passes, for the links back to it. */
  protected readonly lesson = computed(() => this.syllabus.lessonOf(this.attempt().exerciseId));
  protected readonly control = inject(ControlService);
  protected readonly requests = new RequestState();

  /** Flown part by part, each with its own grade. */
  protected readonly split = computed(() => !!this.spec() && inParts(this.spec()!));
  /** The level the recording was begun at, the one the student chose for it. */
  protected readonly flownAt = computed(() => {
    const grade = this.attempt().grade;
    return grade?.tries?.[0]?.grade.level ?? grade?.level ?? 1;
  });
  /** The highest level its tries reached. Null when no pass took it up the ladder. */
  protected readonly climbedTo = computed(() => {
    const top = Math.max(this.flownAt(), ...(this.attempt().grade?.tries ?? []).map((t) => t.grade.level ?? 1));
    return top > this.flownAt() ? top : null;
  });
  protected readonly titleOf = (level: number) => LEVELS[level].title;
  /** A check passed only within its relaxed limits: the pass is one with notes, in amber. */
  protected readonly noted = computed(() => hasNotes(this.attempt().grade ?? undefined));
  protected readonly acceptedMark = acceptedMark;
  protected readonly verdict = computed(() => {
    const summary = this.attempt().summary;
    const spec = this.spec();
    if (!spec || !this.split() || summary?.passed) return passedLabel(summary?.passed, this.noted());
    const numbers = (summary?.partsPassed ?? []).map((id) => partsOf(spec).findIndex((p) => p.id === id) + 1).sort((x, y) => x - y);
    return numbers.length ? `✓ ${numbers.length === 1 ? 'Part' : 'Parts'} ${numbers.join(', ')} passed in this recording` : '✗ No part passed in this recording';
  });
  /** The parts not passed in this recording. */
  protected readonly left = computed(() => {
    const spec = this.spec();
    const attempt = this.attempt();
    if (!spec || !this.split() || attempt.status !== 'finished') return [];
    const passed = new Set(attempt.summary?.partsPassed ?? []);
    return partsOf(spec).filter((p) => !passed.has(p.id));
  });
  /** Needs a connected flight and nothing else being recorded. */
  protected readonly canContinue = computed(() => {
    const state = this.live.state();
    return this.left().length > 0 && !!state?.connected && !state.attempt;
  });

  protected regrade(): Promise<boolean> {
    return this.requests.run(async () => {
      await this.api.regrade(this.attempt().id);
      this.regraded.emit();
    });
  }

  protected remove(): Promise<boolean> {
    const { id, summary } = this.attempt();
    const spec = this.spec();
    // The recording that passed a lesson in parts: with it gone and no other like it, the lesson is no longer passed.
    const wasComplete = !!spec && this.split() && !!summary?.passed;
    const consequence = wasComplete
      ? 'If no other recording holds every part passed, the lesson’s tick is removed.'
      : 'The lesson stays ticked if it is.';
    return this.requests.run(async () => {
      if (!window.confirm(`Delete this recording?\n\nIts debrief, grade, and your marks on it are removed for good. ${consequence} The flight stays in your logbook.\n\nThis can't be undone.`)) return;
      await this.api.deleteAttempt(id);
      const lesson = this.lesson();
      // The lesson stays passed while another way of flying it still holds a passed recording.
      const stillPassed = wasComplete && (await Promise.all(this.syllabus.waysOf(lesson).map((way) => this.partsProgress.refresh(way)))).some(Boolean);
      if (wasComplete && !stillPassed && this.progress.isDone(lesson)) this.progress.toggle(lesson);
      await this.router.navigate(['/exercises', lesson]);
    });
  }

  protected continueRecording(): Promise<boolean> {
    const { id } = this.attempt();
    return this.requests.run(async () => {
      await this.recordings.resume(id, this.left()[0].id);
      await this.router.navigate(['/exercises', this.lesson()]);
    });
  }

  /** Records again at the level this recording began at, and goes back to the lesson to fly it. */
  protected retry(): Promise<boolean> {
    const { exerciseId, grade } = this.attempt();
    const level = grade?.tries?.[0]?.grade.level ?? grade?.level ?? 1;
    return this.requests.run(async () => {
      if (await this.recordings.begin(exerciseId, false, undefined, this.spec()?.setUp?.place === 'parked', level)) await this.router.navigate(['/exercises', this.lesson()]);
    });
  }
}
