import { Component, computed, inject, input } from '@angular/core';
import { ExerciseSpec, LiveAttempt } from '../api.service';
import { ControlService } from '../control.service';
import { SHOW_SKIP_STEP } from '../features';
import { FlyPipService } from '../fly-pip.service';
import { LEVELS, TOP_LEVEL } from '../mastery';
import { OverlayTab } from '../overlay-tab.service';
import { WeatherService } from '../weather.service';
import { RecordingService } from '../recording.service';
import { RequestState } from '../request-state';
import { stepsOf } from '../syllabus.service';
import { flyView } from './fly-view';
import { inParts, partsOf, simOf, tasksOfPart } from './parts';
import { DrillScoreline } from './drill-scoreline';
import { LevelBadge } from './level-badge';
import { StepTargets } from './step-targets';

/** How many failed items of the last try are listed in flight. */
const MISSED_SHOWN = 4;

/**
 * Shows exactly what the overlay shows, plus the buttons the overlay can't have. Nothing else is on the page,
 * so a student who watches only the overlay misses nothing.
 */
@Component({
  selector: 'app-lesson-flying',
  styleUrl: './lesson-flying.scss',
  imports: [StepTargets, DrillScoreline, LevelBadge],
  template: `
    @if (view(); as v) {
      @if (level() > 1) { <app-level-badge class="level" [level]="level()" /> }
      <p class="eyebrow place">{{ v.place }}@if (attempt().tryNumber > 1) { · Try {{ attempt().tryNumber }} }</p>
      @if (lastTry(); as l) { <p class="small last" [class.failed]="!l.passed" [class.noted]="l.noted">{{ l.text }}</p> }
      @if (passedNote(); as note) { <p class="small passed-note"><b>The lesson is passed.</b> {{ note }}</p> }
      @if (missed(); as m) {
        <ul class="missed small" aria-label="What the last try missed">
          @for (x of m.shown; track $index) {
            <li><span>{{ x.label }}</span>@if (x.actual) { <span class="mono">{{ x.actual }}</span> }@if (x.expected) { <span class="muted">standard {{ x.expected }}</span> }</li>
          }
          @if (m.more) { <li class="muted">and {{ m.more }} more in the debrief</li> }
        </ul>
      }
      <!-- The verdict class has no style: dev/browser/lessons.mjs reads a part's result by it. -->
      <p class="say" [class.verdict]="v.done" [class.done]="v.done" [class.failed]="v.failed">{{ v.say }}</p>
      <app-step-targets [targets]="v.targets" />
      @if (v.next) { <p class="upcoming muted">Next: {{ v.next }}</p> }
    }
    @if (attempt().drillScores; as scores) { <app-drill-scoreline [exerciseId]="spec().exerciseId" [partId]="attempt().partId" [scores]="scores" /> }
    @if (attempt().autoEndInS !== undefined) { <p class="small muted">Ending automatically in {{ attempt().autoEndInS?.toFixed(0) }} s.</p> }

    <div class="actions">
      @if (currentStep(); as step) {
        @if (step.confirm) {
          <button type="button" class="primary" [disabled]="off()" (click)="skip(step.taskId, step.stepId)">Done, next</button>
        }
      }
      @if (onward(); as n) {
        <button type="button" class="primary" [disabled]="off()" (click)="anotherTry(n.id)">Next part: {{ n.title }}</button>
      }
      @if (failedPart()) {
        <button type="button" class="primary" [disabled]="off()" (click)="anotherTry()">Restart this part</button>
      }
      <button type="button" class="ghost stop" [class.ready]="allDone()" [disabled]="control.readOnly()" (click)="finish()">End and debrief</button>
      <div class="also">
        @if (currentStep(); as step) {
          @if (!step.confirm && canSkip) { <button type="button" class="ghost" [disabled]="off()" (click)="skip(step.taskId, step.stepId)">Skip step</button> }
        }
        @if (!split()) { <button type="button" class="ghost" title="Starts again from the first step, as a new try." [disabled]="off()" (click)="anotherTry()">Another try</button> }
        @if (partSetUp()) { <button type="button" class="ghost" title="Places your aircraft for the part being flown, then goes on with this recording there: the next try starts by itself." [disabled]="off()" (click)="placeAndContinue()">Reposition and fly again</button> }
        @if (partWeather()) { <button type="button" class="ghost" title="Sets X-Plane’s weather for the part being flown. The recording carries on, and your aircraft is not touched." [disabled]="off()" (click)="setWeather()">Set the weather</button> }
        @if (!unseen()) {
          <button type="button" class="ghost help" [attr.aria-pressed]="help()" [title]="help() ? 'Hides the readings, limits, hold bar, and the instructor’s corrections. What a step still waits for stays, by name. Grading is the same.' : 'Shows the targets and readings, and the instructor names what to correct. Grading is the same.'" [disabled]="off()" (click)="toggleHelp()">{{ help() ? 'Hide help' : 'Show help' }}</button>
        }
        <button type="button" class="ghost cancel" [disabled]="off()" (click)="cancel()">Cancel without a debrief</button>
        @if (tabs.elsewhere() || pip.on()) {
          <span class="overlay-note small">✓ Overlay on</span>
        } @else {
          <button type="button" class="ghost" title="Floats the step being flown and its targets over the sim, for flying on one screen." (click)="pip.open(spec().exerciseId)">Float the overlay</button>
        }
      </div>
      @if (pip.on() && !pip.canAsk) { <p class="small muted">Press the picture-in-picture button on the video in the corner of this page, then drag the picture over X-Plane.</p> }
    </div>

    @if (split()) {
      <ul class="part-list">
        @for (p of parts(); track p.id; let i = $index) {
          <li [class.here]="p.id === attempt().partId">
            <span class="mono n">{{ i + 1 }}</span>
            <span>{{ p.title }}</span>
            <span class="small status" [class.pass]="partStatus(p.id) === '✓'">{{ partStatus(p.id) }}</span>
            @if (p.id !== attempt().partId) { <button type="button" class="link" [disabled]="off()" (click)="anotherTry(p.id)">Fly it</button> } @else { <span><span class="small muted">Flying</span> · <button type="button" class="link" title="Starts this part again from its first step, as a new try." [disabled]="off()" (click)="anotherTry()">Restart</button></span> }
          </li>
        }
      </ul>
    }
    @if (weather.waiting()) { <p class="small muted">Waiting for X-Plane to change the weather. Cloud can take up to a minute to appear.</p> }
    @if (control.readOnly()) { <p class="small muted">Read-only: the controls are with {{ control.holder() }}.</p> }
    @if (requests.error(); as e) { <p class="problem small">{{ e }}</p> }
  `,
})
export class LessonFlying {
  readonly spec = input.required<ExerciseSpec>();
  readonly attempt = input.required<LiveAttempt>();

  private readonly recordings = inject(RecordingService);
  protected readonly weather = inject(WeatherService);
  protected readonly control = inject(ControlService);
  protected readonly pip = inject(FlyPipService);
  protected readonly tabs = inject(OverlayTab);
  protected readonly requests = new RequestState();
  protected readonly canSkip = SHOW_SKIP_STEP;

  protected readonly level = computed(() => this.attempt().level ?? 1);
  /** The top level: nothing is judged in sight, so no part shows how it stands until the debrief, and there is no help to turn on. */
  protected readonly unseen = computed(() => this.level() >= TOP_LEVEL);
  /** The instructor's corrections and the step's targets. Off from the start in an unaided exercise, always off at the top level. */
  protected readonly help = computed(() => this.attempt().help !== false && !this.unseen());

  /**
   * How the try before this one ended, shown while the next is already flown.
   * Names the part when there are several, and the new level when the pass climbed one.
   */
  protected readonly lastTry = computed(() => {
    const attempt = this.attempt();
    const last = attempt.last;
    if (!last || attempt.done) return null;
    const parts = this.parts();
    const at = parts.findIndex((p) => p.id === last.partId);
    const part = this.split() && at >= 0 ? `Part ${at + 1}, ` : '';
    const level = attempt.level ?? 1;
    const climbed = level > last.level ? ` · Now level ${level}, ${LEVELS[level].title}` : '';
    const verdict = last.passed ? (last.noted ? '✓ passed with notes' : '✓ passed') : '✗ not passed';
    return { passed: last.passed, noted: last.passed && !!last.noted, text: `Last try: ${part}${verdict} · ${last.score.toFixed(0)}${climbed}` };
  });

  /**
   * Once the lesson is passed, and for as long as the recording goes on: the student may move on, and what is flown now is optional.
   * A level above 1 is begun only on a passed lesson, so it says the same from its first try.
   */
  protected readonly passedNote = computed(() => {
    if (this.drill() || this.attempt().done) return null;
    const level = this.level();
    if (level <= 1 && !(this.attempt().passedLevel ?? 0)) return null;
    const move = 'Press End and debrief to move on to the next lesson.';
    if (level <= 1) return `${move} Flying it again is optional.`;
    return `${move} Staying is optional: a pass at these tighter limits counts for level ${level}, ${LEVELS[level].title}.`;
  });

  /**
   * What the last try failed, so a try that starts again automatically still says why. Kept while a failed part waits for the student, too.
   * A few at most: the rest are in the debrief.
   */
  protected readonly missed = computed(() => {
    const last = this.attempt().last;
    if (!last || last.passed || !last.missed.length || !this.help()) return null;
    return { shown: last.missed.slice(0, MISSED_SHOWN), more: Math.max(0, last.missed.length - MISSED_SHOWN) };
  });

  /**
   * Whether a part is passed in the recording in progress, at the level being flown or above.
   * Flown for mastery, a part with a try flown to its end stands for it here, since the result is not shown.
   */
  private passedHere(partId: string): boolean {
    const attempt = this.attempt();
    const part = attempt.parts.find((p) => p.partId === partId);
    if (this.unseen()) return partId !== attempt.partId ? !!part?.tries : (part?.tries ?? 0) > 1 || attempt.done;
    return !!part?.passed;
  }

  protected readonly view = computed(() => flyView(this.spec(), this.attempt()));
  protected readonly split = computed(() => inParts(this.spec()));
  protected readonly parts = computed(() => partsOf(this.spec()));
  /** A drill of the Practice tab, flown over and over: stopping is the way out, never leaving something unfinished. */
  private readonly drill = computed(() => !!this.attempt().drillScores);
  /** The lesson is passed in this recording, at some level: ending now leaves nothing unfinished. Flown for mastery, every part has been flown. */
  protected readonly allDone = computed(() => this.drill() || (this.attempt().passedLevel ?? 0) > 0 || (this.unseen() && this.parts().every((p) => this.passedHere(p.id))));
  /**
   * Offered as the main button only once the part being flown is done and passed: the next part not yet passed in this recording,
   * or failing that an earlier one. While a part is being flown, the list of parts is the way to switch.
   */
  protected readonly onward = computed(() => {
    const attempt = this.attempt();
    if (!this.split() || !attempt.done || !(attempt.grade?.passed || this.unseen())) return undefined;
    const parts = this.parts();
    const at = parts.findIndex((p) => p.id === attempt.partId);
    return [...parts.slice(at + 1), ...parts.slice(0, at)].find((p) => !this.passedHere(p.id));
  });
  /** The part being flown is done and not passed: flying it again is the way on, so that is the main button. */
  protected readonly failedPart = computed(() => this.split() && !this.unseen() && this.attempt().done && !!this.attempt().grade && !this.attempt().grade?.passed);
  protected readonly off = computed(() => this.requests.busy() || this.control.readOnly());

  /** For tasks made of ordered steps. A step that waits for the student's word is ended with Done; the others can be skipped. */
  protected readonly currentStep = computed(() => {
    const grade = this.attempt().grade;
    if (!grade) return null;
    for (const task of tasksOfPart(this.spec(), this.attempt().partId)) {
      const result = grade.tasks.find((r) => r.taskId === task.id);
      const steps = stepsOf(task);
      if (!steps || result?.status === 'complete') continue;
      // Holding what the opening established: nothing to press until the first call.
      if (result?.startsInS !== undefined) return null;
      const step = steps.find((s) => !result?.milestones.includes(s.id));
      return step ? { taskId: task.id, stepId: step.id, confirm: !!step.confirm } : null;
    }
    return null;
  });

  protected partStatus(partId: string): string {
    if (this.unseen()) return this.passedHere(partId) ? 'flown' : '';
    if (this.passedHere(partId)) return '✓';
    // The part being flown has a score from its first sample, which says nothing until the part is done.
    if (partId === this.attempt().partId && !this.attempt().done) return '';
    return this.attempt().parts.find((p) => p.partId === partId)?.score !== undefined ? '✗' : '';
  }

  protected skip = (taskId: string, stepId: string) => this.requests.run(() => this.recordings.skipStep(this.attempt().id, taskId, stepId));
  /** Starts the part being flown over, or goes to the part named, at the level being flown. */
  protected anotherTry = (partId?: string) => this.requests.run(() => this.recordings.anotherTry(this.attempt().id, partId));
  /** Undefined for a lesson begun with the aircraft parked: the school can't place the part. */
  protected readonly partSetUp = computed(() => {
    const setUp = simOf(this.spec(), this.attempt().partId).setUp;
    return setUp && setUp.place !== 'parked' ? setUp : undefined;
  });
  /** Back to the runway or onto final for another go, without ending the recording: a set-up is a new sitting of it. */
  protected placeAndContinue = () =>
    this.requests.run(async () => {
      const failsSystems = this.spec().tasks.some((t) => t.failures?.length);
      await this.recordings.placeAndContinue(this.attempt().id, this.spec().exerciseId, this.attempt().partId, failsSystems);
    });
  /** A part can have its own weather. */
  protected readonly partWeather = computed(() => simOf(this.spec(), this.attempt().partId).weather);
  /** For a recording begun in the wrong weather, or a part that needs another wind than the one before. */
  protected setWeather = () => this.requests.run(() => this.weather.set(this.spec(), this.attempt().partId));
  protected toggleHelp = () => this.requests.run(() => this.recordings.setHelp(this.attempt().id, !this.help()));
  protected cancel = () => this.requests.run(async () => void (await this.recordings.cancel(this.attempt().id)));

  /** With parts still not passed, the student is told which first: they can always end, and continue later. */
  protected finish(): Promise<boolean> {
    return this.requests.run(async () => {
      // Parts never passed in this recording, at any level: a pass at a lower level than the one flown now still counts for the course.
      const left = this.split() && !this.drill() && !this.allDone() ? this.parts().filter((p) => !this.attempt().parts.find((s) => s.partId === p.id)?.bestLevel) : [];
      const names = left.map((p) => `${this.parts().indexOf(p) + 1} ${p.title}`).join('\n');
      if (left.length && !window.confirm(`Not passed yet:\n\n${names}\n\nEnd the recording anyway? The lesson needs one recording with every part passed. You can continue this one later, today or another day.`)) return;
      await this.recordings.finish(this.attempt().id);
    });
  }
}
