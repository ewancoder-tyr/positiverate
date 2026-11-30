import { Component, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FlightReplay, ReplayPreferences, ReplaySample } from 'replay';
import { ApiService, AttemptDetail, DetectedRepeat, TaskResult, TryResult } from '../api.service';
import { Crumb, Crumbs } from '../components/crumbs';
import { LessonTabs } from '../components/lesson-tabs';
import { LessonTrail } from '../components/lesson-trail';
import { LoadingFlight } from '../components/loading-flight';
import { DebriefLessons } from '../debrief-lessons.service';
import { DebriefHead } from '../components/debrief-head';
import { DebriefTask, TaskMark } from '../components/debrief-task';
import { TaskView, taskViews } from '../components/debrief-view';
import { TelemetryExplorer } from '../components/telemetry-explorer';
import { LessonInBrief } from '../components/lesson-in-brief';
import { inParts, partsOf } from '../components/parts';
import { CoursesService } from '../courses.service';
import { ControlService } from '../control.service';
import { LiveService } from '../live.service';
import { PartsProgressService } from '../parts-progress.service';
import { minutesSeconds } from '../format';
import { ProgressService } from '../progress.service';
import { RecordingService } from '../recording.service';
import { SCHOOL_REPLAY_SOURCES } from '../replay-sources';
import { RequestState } from '../request-state';
import { SettingsService } from '../settings.service';
import { SyllabusService } from '../syllabus.service';

const ANALYZE = 'debrief.analyze';

/** The debrief of one recording: the verdict, the replay, each try at each part, and each task's assessment, which the student can mark. */
@Component({
  selector: 'app-attempt',
  host: { class: 'lesson-page' },
  styleUrl: './attempt.page.scss',
  imports: [RouterLink, FlightReplay, Crumbs, LessonTrail, LessonTabs, LoadingFlight, DebriefHead, DebriefTask, TelemetryExplorer, LessonInBrief],
  template: `
    @if (lessonId(); as l) {
      <app-lesson-trail [id]="l" />
      <app-lesson-tabs [id]="l" [debrief]="id()" />
    }
    @if (attempt(); as a) {
      @if (!lessonId()) { <app-crumbs [trail]="crumbs()" /> }
      <app-debrief-head [attempt]="a" [spec]="spec()" [title]="exerciseTitle()" [next]="nextOpen()" [tries]="shownTries().length" [problem]="requests.error()" (regraded)="load(id())" />

      @if (a.telemetryKept === false) {
        <p class="muted small analyze-toggle">This recording was restored from a backup without its replay. Its grade stands, but there is no replay or charts, and it can’t be reassessed.</p>
      } @else {
        <label class="toggle analyze-toggle">
          <input type="checkbox" [checked]="analyze()" (change)="setAnalyze(!analyze())" />
          Analyze: show the replay, the charts, and all recorded telemetry
        </label>
      }
      @if (analyzing() && tasks().length) {
        <p class="muted small chart-help">On any chart, drag across a stretch to zoom in on it, and double-click to see everything again. The charts of a task zoom together and read out the same moment.</p>
      }

      @if (a.status === 'finished' && analyzing()) { <app-flight-replay #replay [flight]="flight()" [unavailable]="flightFailed()" [tasks]="viewGrade()?.tasks ?? []" [tryStarts]="tryStarts()" [repeats]="allRepeats()" [sources]="replaySources" [preferences]="replayPreferences" /> }

      @if (shownTries().length > 1) {
        <section class="debrief">
          <header><h2>{{ split() ? 'Parts and tries' : 'Tries' }}</h2></header>
          <div class="choice" role="group" aria-label="Choose a try">
            @for (t of shownTries(); track t.number) {
              <button type="button" [class.on]="activeTry()?.number === t.number" (click)="selectTry(t)">{{ tryLabel(t) }}: {{ tryPassed(t) ? '✓' : '✗' }} <span class="mono">{{ t.grade.score.toFixed(0) }}</span>@if ((t.grade.level ?? 1) > 1) { <span class="small"> · level {{ t.grade.level }}</span> }</button>
            }
          </div>
          <p class="muted small">Each try is graded on its own. The assessment below is for the try you select.@if (leftEarly(); as n) { {{ n === 1 ? ' One try that was' : ' ' + n + ' tries that were' }} left before the part was finished {{ n === 1 ? 'is' : 'are' }} not shown.}</p>
        </section>
      }

      @if (activeTry()?.possibleRepeats?.length) {
        <section class="debrief">
          <p class="small">It looks like you may have flown this maneuver again after the graded part. This was detected automatically and could be wrong, so it isn’t graded. To be graded, use Another try.</p>
          <div class="choice">
            @for (r of activeTry()?.possibleRepeats; track r.startS) {
              <button type="button" (click)="seekRepeat(r)">At <span class="mono">{{ clock(r.startS) }}</span></button>
            }
          </div>
        </section>
      }

      @for (note of viewGrade()?.integrity?.notes; track note) {
        <p class="muted small">{{ note }}</p>
      }
      @for (issue of viewGrade()?.integrity?.issues; track issue) {
        <p class="gap"><b>Doesn’t count.</b> {{ issue }}</p>
      }

      @if (brief(); as b) { <app-lesson-in-brief [brief]="b" past /> }

      @for (v of tasks(); track v.spec.id) {
        <app-debrief-task [task]="v" [passed]="taskPassed(v.result)" [marks]="marksOfTry()" [charts]="analyzing()" (marked)="setMark($event)" />
      }

      @if (analyzing() && a.fields.length) { <app-telemetry-explorer [attemptId]="id()" [fields]="a.fields" /> }

      <p class="muted small">Graded at {{ a.grade?.strictness }} strictness, grader version {{ a.grade?.graderVersion }}, syllabus version {{ a.grade?.syllabusVersion }}. The full telemetry is kept with the flight.</p>

      <nav class="pager">
        <a [routerLink]="['/exercises', lessonOf(a.exerciseId)]">← Back to {{ exerciseTitle() }}</a>
        @if (place()?.next; as n) {
          @if (nextOpen()) {
            <a [routerLink]="['/exercises', n.id]">Next: <span class="mono">{{ n.code }}</span> {{ n.title }} →</a>
          } @else {
            <span title="Opens when this exercise is passed or marked as done"><span class="mono">{{ n.code }}</span> {{ n.title }} <span class="chip">Locked</span></span>
          }
        }
      </nav>
    } @else if (otherCourse(); as other) {
      <p class="empty">This recording belongs to another course, {{ other.title }}. Its debrief opens in that course.
        <button type="button" class="ghost" [disabled]="control.readOnly()" (click)="openInCourse(other.id)">Take that course and open the debrief</button>
      </p>
    } @else if (loadError(); as e) {
      <p class="empty">{{ e }} <a routerLink="/plan">Back to the flight plan</a></p>
    } @else {
      <app-loading-flight label="Standby, loading the recording." />
    }
  `,
})
export class AttemptPage {
  readonly id = input.required<string>();
  private readonly api = inject(ApiService);
  private readonly router = inject(Router);
  private readonly progress = inject(ProgressService);
  private readonly syllabus = inject(SyllabusService);
  private readonly recordings = inject(RecordingService);
  private readonly live = inject(LiveService);
  private readonly partsProgress = inject(PartsProgressService);
  private readonly settings = inject(SettingsService);
  protected readonly control = inject(ControlService);
  protected readonly requests = new RequestState();

  protected readonly attempt = signal<AttemptDetail | null>(null);
  private readonly lessons = inject(DebriefLessons);
  /** Known before the recording arrives where a page has said so (DebriefLessons), so the trail and tabs stay up while the rest loads. */
  protected readonly lessonId = computed(() => {
    const id = this.attempt()?.exerciseId ?? this.lessons.of(this.id());
    return id && this.syllabus.exerciseById(id) ? this.syllabus.lessonOf(id) : undefined;
  });
  protected readonly loadError = signal<string | null>(null);
  private readonly courses = inject(CoursesService);
  /** The recording was made in another course. The app holds one course at a time, so it can't be shown here. */
  protected readonly otherCourse = signal<{ id: string; title: string } | null>(null);
  protected readonly place = computed(() => this.syllabus.placeOf(this.attempt()?.exerciseId ?? ''));
  /** The next exercise, when it isn't locked. */
  protected readonly nextOpen = computed(() => {
    const next = this.place()?.next;
    return next && !this.progress.isLocked(next.id) ? next : undefined;
  });
  private readonly replay = viewChild<FlightReplay>('replay');
  /** Read when the replay comes on the page: the replay library asks the school for nothing. */
  protected readonly flight = signal<ReplaySample[] | null>(null);
  protected readonly flightFailed = signal(false);
  protected readonly replaySources = SCHOOL_REPLAY_SOURCES;
  /** The replay's choices are stored with this device's settings. */
  protected readonly replayPreferences: ReplayPreferences = this.settings;
  private readonly selectedTry = signal<number | null>(null);

  protected readonly tries = computed<TryResult[]>(() => this.attempt()?.grade?.tries ?? []);
  /** Without the tries left before their part was finished, which the server tells apart. */
  protected readonly shownTries = computed(() => {
    const shown = new Set(this.attempt()?.shownTries ?? []);
    return this.tries().filter((t) => shown.has(t.number));
  });
  protected readonly leftEarly = computed(() => this.tries().length - this.shownTries().length);

  /**
   * The try on show: the one selected; or else, while a flown part is not passed, that part's best try, since it is what the student
   * came to study; or else the first that passed; or else the best.
   */
  protected readonly activeTry = computed<TryResult | undefined>(() => {
    const tries = this.shownTries();
    const summaries = this.attempt()?.summary?.tries;
    const notPassed = this.attempt()?.grade?.parts?.find((p) => !p.passed && p.bestTry !== undefined && p.bestTry !== null);
    return tries.find((t) => t.number === this.selectedTry())
      ?? tries.find((t) => t.number === notPassed?.bestTry)
      ?? tries.find((t) => summaries?.[t.number - 1]?.passed)
      ?? [...tries].sort((a, b) => b.grade.score - a.grade.score)[0];
  });
  protected readonly viewGrade = computed(() => this.activeTry()?.grade ?? this.attempt()?.grade);
  protected readonly tryStarts = computed(() => this.tries().slice(1).map((t) => t.startS));
  protected readonly allRepeats = computed(() => this.tries().flatMap((t) => t.possibleRepeats));
  private readonly activeNumber = computed(() => this.activeTry()?.number ?? 1);
  /** Each try has its own marks. */
  protected readonly marksOfTry = computed(() => (this.attempt()?.marks ?? []).filter((m) => m.try === this.activeNumber()));

  protected readonly exerciseTitle = computed(() => this.syllabus.exerciseById(this.attempt()?.exerciseId ?? '')?.title ?? 'Exercise');
  protected readonly spec = computed(() => this.syllabus.spec(this.attempt()?.exerciseId ?? ''));
  protected readonly lessonOf = (exerciseId: string): string => this.syllabus.lessonOf(exerciseId);
  protected readonly split = computed(() => !!this.spec() && inParts(this.spec()!));
  /** The short theory of what was flown: of the part of the try on show, or of the lesson when it isn't flown in parts. */
  protected readonly brief = computed(() => {
    const spec = this.spec();
    if (!spec) return undefined;
    if (!this.split()) return this.syllabus.exerciseById(spec.exerciseId)?.inBrief;
    return partsOf(spec).find((p) => p.id === this.activeTry()?.partId)?.brief;
  });

  /** Off, a debrief is the verdict and the assessment only. Kept on this device. */
  protected readonly analyze = signal(this.settings.flag(ANALYZE, true));
  /** Analyze is on, and the recording still has the telemetry to show. */
  protected readonly analyzing = computed(() => this.analyze() && this.attempt()?.telemetryKept !== false);
  protected setAnalyze(on: boolean): void {
    this.analyze.set(on);
    this.settings.save(ANALYZE, on);
  }

  /** Only for a recording of an exercise the course doesn't have: every other debrief has the lesson's trail and tabs. */
  protected readonly crumbs = computed<Crumb[]>(() => {
    const exerciseId = this.syllabus.lessonOf(this.attempt()?.exerciseId ?? '');
    const place = this.place();
    return [
      ...(place ? [{ label: 'Flight plan', link: '/plan' }] : []),
      { label: place?.listLabel ?? 'Flight plan', link: place?.listPath ?? '/plan', fragment: 'ex-' + exerciseId },
      { label: this.exerciseTitle(), link: ['/exercises', exerciseId] },
      { label: 'Debrief' },
    ];
  });

  protected readonly tasks = computed<TaskView[]>(() => {
    const attempt = this.attempt();
    const spec = this.spec();
    const grade = this.viewGrade();
    return attempt && grade && spec ? taskViews(attempt, spec, grade) : [];
  });

  constructor() {
    effect(() => {
      const id = this.id();
      untracked(() => void this.load(id));
    });
    // The flight is read once each time the replay comes on the page (the debrief opened, Analyze switched on).
    effect(() => {
      const shown = !!this.replay();
      untracked(() => {
        this.flight.set(null);
        this.flightFailed.set(false);
        const id = this.attempt()?.id;
        if (!shown || !id) return;
        const current = () => this.attempt()?.id === id;
        this.api.replay(id).then((samples) => current() && this.flight.set(samples), () => current() && this.flightFailed.set(true));
      });
    });
    effect(() => {
      const attempt = this.attempt();
      const spec = this.spec();
      untracked(() => {
        if (attempt?.summary?.passed) this.progress.markDone(this.syllabus.lessonOf(attempt.exerciseId));
        if (attempt && spec && inParts(spec)) void this.partsProgress.refresh(spec);
      });
    });
  }

  protected async load(id: string): Promise<void> {
    this.loadError.set(null);
    this.otherCourse.set(null);
    // The router reuses this page for another recording: the one shown before must not stay up under the new address.
    if (this.attempt()?.id !== id) {
      this.attempt.set(null);
      this.selectedTry.set(null);
    }
    // An answer that arrives after the page has moved on to another recording is dropped.
    const current = () => id === this.id();
    try {
      const attempt = await this.api.attempt(id);
      if (!current()) return;
      if (this.api.courseId !== null && attempt.courseId !== this.api.courseId) {
        const title = this.courses.all().find((c) => c.manifest.id === attempt.courseId)?.manifest.title;
        if (title) this.otherCourse.set({ id: attempt.courseId, title });
        else this.loadError.set('This recording belongs to a course that is no longer installed.');
        return;
      }
      this.lessons.remember(id, attempt.exerciseId);
      this.attempt.set(attempt);
    } catch (e) {
      if (current()) this.loadError.set((e as Error).message);
    }
  }

  protected openInCourse(courseId: string): void {
    this.progress.chooseCourse(courseId, `/attempts/${this.id()}`).catch((e: Error) => this.loadError.set(e.message));
  }

  protected taskPassed(r: TaskResult): boolean {
    const summary = this.attempt()?.summary;
    return (summary?.tries?.[this.activeNumber() - 1] ?? summary)?.taskPassed[r.taskId] ?? r.passed;
  }

  /** "Try 2", or with parts "Ailerons · try 2", counting the tries at that part. */
  protected tryLabel(t: TryResult): string {
    const spec = this.spec();
    if (!spec || !this.split()) return `Try ${t.number}`;
    const title = partsOf(spec).find((p) => p.id === t.partId)?.title ?? '';
    const nth = this.shownTries().filter((o) => o.partId === t.partId && o.number <= t.number).length;
    return nth > 1 ? `${title} · try ${nth}` : title;
  }

  protected tryPassed(t: TryResult): boolean {
    return this.attempt()?.summary?.tries?.[t.number - 1]?.passed ?? t.grade.passed;
  }

  protected selectTry(t: TryResult): void {
    this.selectedTry.set(t.number);
    this.replay()?.seekTo(t.startS);
  }

  protected seekRepeat(r: DetectedRepeat): void {
    this.replay()?.seekTo(r.startS);
  }

  /** Time into the recording, as shown on the replay timeline. */
  protected clock(simS: number): string {
    return minutesSeconds(simS - (this.attempt()?.startSimS ?? simS));
  }

  /** Takes the marks and the result back as the server now counts them. */
  protected setMark(mark: TaskMark): Promise<boolean> {
    return this.requests.run(async () => {
      const attempt = this.attempt();
      if (!attempt) return;
      const { marks, summary } = await this.api.setMark(attempt.id, { ...mark, try: this.activeNumber() });
      this.attempt.set({ ...attempt, marks, summary });
    });
  }
}
