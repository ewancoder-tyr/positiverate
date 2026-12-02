import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { ExerciseSpec } from '../api.service';
import { ControlService } from '../control.service';
import { FlyPipService } from '../fly-pip.service';
import { InstructorVoice } from '../instructor-voice.service';
import { LiveService } from '../live.service';
import { LEVELS, TOP_LEVEL, tighter } from '../mastery';
import { ProgressService } from '../progress.service';
import { PlaneGlyph } from 'ui';
import { MasteryLadder } from './mastery-ladder';
import { OverlayTab } from '../overlay-tab.service';
import { PartsProgressService } from '../parts-progress.service';
import { RecordingService } from '../recording.service';
import { RequestState } from '../request-state';
import { SyllabusService } from '../syllabus.service';
import { StartPlaceService } from '../start-place.service';
import { WeatherService, weatherSummary } from '../weather.service';
import { ConnectionState } from './connection-state';
import { inParts, partsOf, simOf } from './parts';

/** What to tell a student who is on the ground for an exercise that starts in flight, by where the exercise starts. */
const GROUNDED: Record<string, string> = {
  air: 'You are on the ground, and this exercise is flown in the air. Let the school place you there, or begin and take off: the ground before your takeoff doesn’t count against you.',
  final: 'You are on the ground, and this exercise starts on final. Fly the pattern to final first, or let the school place you there.',
};

const REPOSITION_NOTES: Record<string, string> = {
  final: 'Moves your aircraft onto final at the closest airport, into the wind.',
  runway: 'Moves your aircraft onto the runway at the closest airport, into the wind.',
  air: 'Moves your aircraft into the air, ready to start, as an instructor would hand it to you.',
  parked: 'Starts the engine if it is off, with X-Plane’s quick start. The aircraft is not moved.',
};

/** Nothing here needs remembering: the instructor says each step once the recording runs. */
@Component({
  selector: 'app-lesson-start',
  styleUrl: './lesson-start.scss',
  imports: [ConnectionState, MasteryLadder, PlaneGlyph],
  template: `
    @if (split()) {
      <div class="part-choice" role="radiogroup" aria-label="The part to begin with">
        @for (p of parts(); track p.id; let i = $index) {
          <button type="button" role="radio" [attr.aria-checked]="p.id === chosen()" [class.on]="p.id === chosen()" (click)="picked.set(p.id)">
            <span class="mono n">{{ i + 1 }}</span>
            <span class="t">{{ p.title }}</span>
            @if (passed().has(p.id)) { <span class="pass mono">✓ {{ scores().get(p.id)?.toFixed(0) }}</span> }
          </button>
        }
      </div>
      <p class="small muted parts-note">
        @if (standing().complete) { @if (!ladder()) { <span class="all-passed">✓ Passed.</span> } Fly any part again whenever you like. }
        @else if (standing().resumable; as r) { {{ r.partsPassed.length }} of {{ parts().length }} parts passed in your last recording. Continue it to finish the lesson. }
        @else if (practice()) { Each drill is scored on its own. Pick one, and do it as often as you like. }
        @else { Pass every part in one recording. You can end early and continue another day. }
      </p>
    }

    @if (ladder(); as m) {
      <div class="mastery">
        <app-mastery-ladder [standing]="m" />
        <p class="small muted">The lesson is passed, and that is all the course asks for. The levels above are the same lesson at tighter limits, for when you come back to get better.</p>
        @if (levels().length > 1) {
          <div class="level-choice" role="radiogroup" aria-label="The level to fly">
            @for (l of levels(); track l) {
              <button type="button" role="radio" [attr.aria-checked]="l === level()" [class.on]="l === level()" (click)="pickedLevel.set(l)">{{ l }} · {{ titleOf(l) }}</button>
            }
          </div>
          <p class="small muted">Level {{ level() }}: {{ levelNote() }}</p>
        }
      </div>
    }

    @if (setup().length) {
      <ul class="before">
        @for (s of setup(); track s) { <li>{{ s }}</li> }
      </ul>
    }

    @if (caution(); as c) { <p class="caution" role="note"><b>Caution.</b> {{ c }}</p> }
    @if (spec().unaided) { <p class="small muted unaided">Flown without help: the calls, and the name of anything a step still waits for, with no readings and no corrections. Show help is there in flight if you need it.</p> }

    @if (!live.state()?.connected) { <p class="offline"><app-connection-state /></p> }
    @if (grounded(); as g) { <p class="gap grounded">{{ g }}</p> }
    @if (failsSystems()) {
      <label class="agree">
        <input type="checkbox" [checked]="agreed()" (change)="agreed.set(!agreed())" />
        At some point in this lesson the school fails a system of your aircraft, without warning. It is repaired when the recording ends. I agree to that.
      </label>
    }

    <div class="go">
      @if (carryOn(); as r) {
        <button type="button" class="primary begin" [disabled]="cannotBegin()" (click)="resume(r.id)">Continue the recording <app-plane-glyph /></button>
      } @else if (grounded()) {
        <button type="button" class="primary begin" [disabled]="cannotBegin()" [title]="repositionNote()" (click)="start(true, level())">Reposition and begin <app-plane-glyph /></button>
      } @else {
        <button type="button" class="primary begin" [disabled]="cannotBegin()" (click)="start(false, level())">Begin exercise <app-plane-glyph /></button>
      }
      <div class="also">
        @if (carryOn() || grounded()) {
          <button type="button" class="ghost" [disabled]="cannotBegin()" [title]="carryOn() ? 'Begins a new recording, with no part passed yet.' : 'Begins recording where you are.'" (click)="start(false, level())">Begin exercise</button>
        }
        @if (standing().complete && standing().resumable; as r) {
          <button type="button" class="ghost" [disabled]="cannotBegin()" title="Carries on with the recording you ended last, at its level." (click)="resume(r.id)">Continue the last recording{{ (r.level ?? 1) > 1 ? ' at level ' + r.level : '' }}</button>
        }
        @if (sim().setUp && !grounded()) {
          <button type="button" class="ghost" [disabled]="cannotBegin()" [title]="repositionNote()" (click)="start(true, level())">{{ parked() ? 'Start the engine and begin' : 'Reposition and begin' }}</button>
        }
        @if (standing().resumable; as r) {
          @if (sim().setUp && !parked()) {
            <button type="button" class="ghost" [disabled]="cannotBegin()" [title]="repositionNote() + ' Then continues the recording at the part chosen.'" (click)="resume(r.id, true)">Reposition and continue</button>
          }
        }
        @if (sim().weather) {
          <button type="button" class="ghost" [disabled]="cannotChangeSim()" [title]="weatherNote()" (click)="setWeather()">Set the weather</button>
        }
        @if (spec().startPlace; as place) {
          <button type="button" class="ghost" [disabled]="cannotChangeSim()" [title]="'Loads a new flight in X-Plane at ' + place.name + ', cold and dark. Asks first.'" (click)="goToPlace()">Start at the lesson’s airport</button>
        }
        @if (tabs.elsewhere() || pip.on()) {
          <span class="overlay-note small">✓ Overlay on</span>
        } @else {
          <button type="button" class="ghost" title="Floats the step being flown and its targets over the sim, for flying on one screen." (click)="pip.open(spec().exerciseId)">Float the overlay</button>
        }
      </div>
      @if (pip.on() && !pip.canAsk) { <p class="small muted">Press the picture-in-picture button on the video in the corner of this page, then drag the picture over X-Plane.</p> }
      @if (control.readOnly()) { <p class="small muted">Read-only: the controls are with {{ control.holder() }}.</p> }
      @if (weather.waiting()) { <p class="small muted">Waiting for X-Plane to change the weather. Cloud can take up to a minute to appear.</p> } @else if (weatherSet(); as w) { <p class="small muted">{{ w }}</p> }
      @if (placeReached(); as p) { <p class="small muted">{{ p }}</p> }
      @if (requests.error(); as e) { <p class="problem small">{{ e }}</p> }
    </div>
  `,
})
export class LessonStart {
  readonly spec = input.required<ExerciseSpec>();
  readonly setup = input<string[]>([]);

  private readonly recordings = inject(RecordingService);
  private readonly syllabus = inject(SyllabusService);
  /** A practice lesson is not part of the course: its parts are drills to repeat, not a lesson to finish. */
  protected readonly practice = computed(() => this.syllabus.isPractice(this.spec().exerciseId));
  private readonly partsProgress = inject(PartsProgressService);
  private readonly voice = inject(InstructorVoice);
  protected readonly weather = inject(WeatherService);
  private readonly startPlace = inject(StartPlaceService);
  protected readonly live = inject(LiveService);
  protected readonly control = inject(ControlService);
  protected readonly pip = inject(FlyPipService);
  protected readonly tabs = inject(OverlayTab);
  protected readonly requests = new RequestState();

  /** Flown part by part, each with its own grade, or in one piece. */
  protected readonly split = computed(() => inParts(this.spec()));
  protected readonly parts = computed(() => partsOf(this.spec()));
  /** The parts that count as passed before a recording begins: those of the recording that can be continued, or all once the lesson is passed. */
  protected readonly standing = computed(() => this.partsProgress.standing(this.spec().exerciseId)());
  protected readonly passed = computed(() => this.standing().passed);
  protected readonly scores = computed(() => this.standing().scores);
  /**
   * The recording to finish first: the latest one, while it lacks a part and the lesson isn't passed yet. Once the lesson is passed,
   * a recording left unpassed (a level above flown for a moment) is only offered beside the levels, never in their place.
   */
  protected readonly carryOn = computed(() => (this.standing().complete ? undefined : this.standing().resumable));
  /** The part the student picked to begin with. Until they pick, the first one not yet passed. */
  protected readonly picked = signal<string | null>(null);
  protected readonly chosen = computed(() => {
    const parts = this.parts();
    return parts.find((p) => p.id === this.picked())?.id ?? (parts.find((p) => !this.passed().has(p.id)) ?? parts[0]).id;
  });

  private readonly progress = inject(ProgressService);
  /** Shown once the lesson is passed. Not for precision practice, which has its own scores, and not when the student has hidden the levels. */
  protected readonly ladder = computed(() => {
    const mastery = this.standing().mastery;
    return mastery.level > 0 && !this.practice() && !this.spec().noLadder && !this.progress.hideMastery() ? mastery : null;
  });
  /** The levels a new recording can be flown at: every one up to the one above the highest passed. Only level 1 before a pass. */
  protected readonly levels = computed(() => {
    const mastery = this.ladder();
    const highest = mastery ? Math.min(TOP_LEVEL, mastery.level + 1) : 1;
    return Array.from({ length: highest }, (_, i) => i + 1);
  });
  /** The level the student picked. Until they pick, the highest open to them: the next one up the ladder. */
  protected readonly pickedLevel = signal<number | null>(null);
  protected readonly level = computed(() => {
    const levels = this.levels();
    const picked = this.pickedLevel();
    return picked && levels.includes(picked) ? picked : levels[levels.length - 1];
  });
  protected readonly titleOf = (level: number) => LEVELS[level].title;
  protected readonly levelNote = computed(() => {
    const level = this.level();
    const blind = level === TOP_LEVEL ? ' No help in flight: the calls and what a step still waits for, no readings or corrections, and the result is shown only in the debrief.' : '';
    return `a new recording graded with ${tighter(level)}. Every part must be passed in it.${blind}`;
  });

  /** The sim can't be changed from here now: no flight is connected, a request is on its way, or another device has the controls. */
  protected readonly cannotChangeSim = computed(() => !this.live.state()?.connected || this.requests.busy() || this.control.readOnly());

  /** The exercise fails systems of the aircraft while it is flown, which the student must agree to before any recording of it. */
  protected readonly failsSystems = computed(() => this.spec().tasks.some((t) => t.failures?.length));
  protected readonly agreed = signal(false);
  protected readonly cannotBegin = computed(() => this.cannotChangeSim() || (this.failsSystems() && !this.agreed()));

  /** The safety caution of the part chosen, to be read before it is flown. Only that part's: nothing is said while another is chosen. */
  protected readonly caution = computed(() => (this.split() ? this.parts().find((p) => p.id === this.chosen())?.caution : undefined));

  /** A part can have its own placement and weather. */
  protected readonly sim = computed(() => simOf(this.spec(), this.split() ? this.chosen() : undefined));

  protected readonly weatherNote = computed(() => {
    const weather = this.sim().weather;
    return weather ? `Sets X-Plane’s weather for this exercise: ${weatherSummary(weather)}. Your aircraft is not touched.` : '';
  });
  /** What the last change of weather did, as the connector reported it. */
  protected readonly weatherSet = computed(() => {
    const result = this.live.state()?.weather;
    return result?.ok ? result.note : null;
  });

  /** What the last new flight at the lesson's own place did, as the connector reported it. */
  protected readonly placeReached = computed(() => {
    const result = this.live.state()?.startFlight;
    return result?.ok ? result.note : null;
  });

  /**
   * Set while the aircraft is on the ground and the exercise starts in flight: what to say about it.
   * An exercise with no set-up, or one set up on the runway, belongs on the ground, and an aircraft that doesn't say where it is gets no warning.
   */
  protected readonly grounded = computed(() => {
    const setUp = this.sim().setUp;
    if (!setUp || this.live.state()?.onGround !== true) return null;
    return GROUNDED[setUp.place ?? 'air'] ?? null;
  });

  /** The exercise is flown on the ground where the aircraft stands: its set-up starts the engine and moves nothing. */
  protected readonly parked = computed(() => this.sim().setUp?.place === 'parked');
  protected readonly repositionNote = computed(() => REPOSITION_NOTES[this.sim().setUp?.place ?? 'air']);

  constructor() {
    effect(() => {
      // A different exercise: whatever part was picked belonged to the one before.
      if (this.spec()) untracked(() => (this.picked.set(null), this.pickedLevel.set(null), this.agreed.set(false)));
    });
    // An overlay held by its own tab shows the lesson that is open here.
    effect(() => this.tabs.viewing(this.spec().exerciseId));
  }

  protected start(reposition: boolean, level = 1): Promise<boolean> {
    return this.requests.run(async () => {
      if (await this.recordings.begin(this.spec().exerciseId, reposition, this.split() ? this.chosen() : undefined, this.parked(), level, this.agreed())) this.preloadVoice();
    });
  }

  protected resume(id: string, reposition = false): Promise<boolean> {
    return this.requests.run(async () => {
      if (reposition && !(await this.recordings.place(this.spec().exerciseId, this.chosen()))) return;
      await this.recordings.resume(id, this.chosen(), this.agreed());
      this.preloadVoice();
    });
  }

  /** Sets the weather only: no recording begins, and the aircraft stays as it is. */
  protected setWeather(): Promise<boolean> {
    return this.requests.run(() => this.weather.set(this.spec(), this.split() ? this.chosen() : undefined));
  }

  /** Loads a new flight at the lesson's own place, once the student confirms. No recording begins. */
  protected goToPlace(): Promise<boolean> {
    return this.requests.run(() => this.startPlace.go(this.spec()));
  }

  /**
   * Preloads the prompts' audio only after the recording has begun: a browser sends a site only a few requests at a time,
   * so dozens of prompts asked for first would hold up the request that begins the recording.
   */
  private preloadVoice(): void {
    this.voice.preload(this.spec().tasks.flatMap((t) => t.guide.map((g) => g.say)));
  }
}
