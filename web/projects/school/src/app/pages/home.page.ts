import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService, Logbook } from '../api.service';
import { CoursesService } from '../courses.service';
import { LiveService } from '../live.service';
import { Exercise } from '../syllabus.service';
import { ProgressService } from '../progress.service';
import { hoursMinutes } from '../format';
import { SyllabusService } from '../syllabus.service';
import { DebriefLessons } from '../debrief-lessons.service';
import { SkillStanding } from '../api/contracts';
import { SkillScore } from '../components/skill-score';
import { PlaneGlyph } from 'ui';
import { WipMark } from '../components/wip-mark';

const UPCOMING = 3;
const RECENT = 5;

@Component({
  selector: 'app-home',
  styleUrl: './home.page.scss',
  imports: [RouterLink, DatePipe, SkillScore, PlaneGlyph, WipMark],
  template: `
    <header class="page-head">
      <p class="eyebrow">{{ course }}@if (unfinished) { <app-wip-mark /> } · {{ aircraft }}</p>
      <h1>Your training</h1>
      <p class="lede">
        @if (progress.nextUp(); as next) {
          Stage {{ next.stage }} of {{ stageCount }}: {{ stageTitle(next.stage) }}. {{ progress.doneCount() }} of {{ progress.total }} lessons done.
        } @else {
          Main course complete: all {{ progress.total }} lessons done.
        }
      </p>
      @if (unfinished) { <p class="muted small wip-note"><app-wip-mark class="lead" />This course is unfinished: it has not been reviewed or tested.</p> }
      @if (!tourOpen()) {
        <button type="button" class="ghost help-btn" (click)="showTour.set(true)">How it works</button>
      }
    </header>

    @if (tourOpen()) {
      <section class="panel tour" aria-label="How it works">
        <h2>{{ progress.welcomed() ? 'How it works' : 'New here? How it works' }}</h2>
        <ol class="tour-steps">
          <li><b>Read.</b> Open your next lesson below. It starts with a short briefing on what you are about to fly.</li>
          <li><b>Fly.</b> Start X-Plane in the {{ aircraft }}, press Begin exercise, and follow the voice instructor.</li>
          <li><b>Debrief.</b> Press End and debrief to see how the flight went against the standard.</li>
          <li><b>Move on.</b> A passed lesson opens the next one. The debrief takes you straight to it.</li>
        </ol>
        <div class="tour-actions">
          <a class="primary" routerLink="/welcome">Read the full guide</a>
          <button type="button" class="ghost" (click)="hideTour()">Got it, hide this</button>
        </div>
      </section>
    }

    @if (flying(); as f) {
      <a class="flying" [routerLink]="['/exercises', f.id]">
        <span class="link-state on"><i></i>Recording in progress</span>
        <span><span class="mono">{{ f.code }}</span> {{ f.title }}</span>
        <span class="go">Return to the exercise →</span>
      </a>
    }

    <div class="home-grid">
      <div>
        @if (progress.nextUp(); as next) {
          <a class="next" [routerLink]="['/exercises', next.id]">
            <span class="eyebrow">{{ progress.doneCount() ? 'Continue' : 'Start' }} · Stage {{ next.stage }} · {{ sectionTitle(next) }}</span>
            <span class="next-title"><span class="mono">{{ next.code }}</span> {{ next.title }}</span>
            <span class="muted">{{ next.tagline }}</span>
            <span class="next-go">Open the lesson <app-plane-glyph /></span>
          </a>
          @if (upcoming().length) {
            <h2 class="home-h">After that</h2>
            <ul class="log">
              @for (e of upcoming(); track e.id) {
                <li [class.locked]="progress.isLocked(e.id)">
                  @if (progress.isLocked(e.id)) {
                    <div class="row">
                      <span class="mono code">{{ e.code }}</span>
                      <span class="log-main"><span class="log-title">{{ e.title }}</span><span class="muted small">{{ e.tagline }}</span></span>
                    </div>
                  } @else {
                    <a [routerLink]="['/exercises', e.id]">
                      <span class="mono code">{{ e.code }}</span>
                      <span class="log-main"><span class="log-title">{{ e.title }}</span><span class="muted small">{{ e.tagline }}</span></span>
                    </a>
                  }
                </li>
              }
            </ul>
          }
          <p class="home-more small"><a class="inline" [routerLink]="['/plan', next.stage]" [fragment]="'ex-' + next.id">See all of stage {{ next.stage }} →</a></p>
        } @else {
          <div class="next">
            <span class="eyebrow">Course complete</span>
            <span class="next-title">All {{ progress.total }} lessons done.</span>
            <span class="muted">Fly any of them again from the <a class="inline" routerLink="/plan">flight plan</a>, or take another course.</span>
            <a class="next-go" routerLink="/courses">See more courses <app-plane-glyph /></a>
          </div>
        }
      </div>

      <div>
        <div class="stats ruled">
          <div><span class="eyebrow">Total time</span><b class="mono">{{ book() ? hours(book()!.totals.seconds) : '–' }}</b></div>
          <div><span class="eyebrow">Flights</span><b class="mono">{{ book()?.totals?.flights ?? '–' }}</b></div>
          <div><span class="eyebrow">Landings</span><b class="mono">{{ book()?.totals?.landings ?? '–' }}</b></div>
          <div><span class="eyebrow">Lessons</span><b class="mono">{{ progress.doneCount() }}/{{ progress.total }}</b></div>
        </div>

        <h2 class="home-h">Latest debriefs</h2>
        @if (recent().length) {
          <ul class="log recent">
            @for (r of recent(); track r.attemptId) {
              <li>
                <a [routerLink]="['/attempts', r.attemptId]" (click)="lessons.remember(r.attemptId, r.exerciseId)">
                  <span class="result" [class.pass]="r.passed">{{ r.passed ? '✓' : '✗' }}</span>
                  <span class="log-main"><span>{{ r.title }}</span><span class="muted small">{{ r.at | date: 'd MMM, HH:mm' }}</span></span>
                </a>
              </li>
            }
          </ul>
          <p class="home-more small"><a class="inline" routerLink="/logbook">Open the logbook →</a></p>
        } @else {
          <p class="muted small">{{ offline() ? 'The server isn’t running, so flights can’t be read right now.' : 'Nothing logged yet. Your debriefs show up here after your first flight.' }}</p>
        }
      </div>
    </div>

    @if (skills().length) {
      <h2 class="home-h">Precision practice · optional</h2>
      <div class="skills">
        @for (s of skills(); track s.id) {
          <a class="skill" routerLink="/practice"><app-skill-score [title]="s.title" [standing]="s.standing" /></a>
        }
      </div>
    }

    <h2 class="home-h">Course progress</h2>
    <ol class="route" aria-label="Progress by stage">
      @for (s of stages(); track s.number) {
        @let current = s.number === progress.nextUp()?.stage;
        <li [class.complete]="s.done === s.total" [class.current]="current" [style.--flown]="s.total ? s.done / s.total : 0">
          <span class="leg" aria-hidden="true"></span>
          @if (current) { <app-plane-glyph class="ownship" /> }
          <a [routerLink]="['/plan', s.number]">
            <span class="fix mono">{{ s.number }}</span>
            <span class="route-label">{{ s.title }}</span>
            <span class="mono muted small">{{ s.done }}/{{ s.total }}</span>
          </a>
        </li>
      }
    </ol>

    <h2 class="home-h">More courses</h2>
    <div class="other-courses">
      @for (c of otherCourses(); track c.manifest.id) {
        <a class="link-card" routerLink="/courses">
          <b>{{ c.manifest.title }}@if (c.manifest.unfinished) { <app-wip-mark /> }</b>
          <span class="mono muted small">{{ c.done }}/{{ c.lessons }} lessons</span>
        </a>
      }
      <a class="link-card catalog" routerLink="/courses">
        <b>Course catalog</b>
        <span class="muted small">Download more courses →</span>
      </a>
    </div>
  `,
})
export class HomePage {
  private readonly syllabus = inject(SyllabusService);
  protected readonly course = this.syllabus.manifest?.title ?? '';
  /** Marked beside the course's name, and said once in plain words here. */
  protected readonly unfinished = !!this.syllabus.manifest?.unfinished;
  protected readonly aircraft = this.syllabus.aircraftName;
  protected readonly progress = inject(ProgressService);
  private readonly courses = inject(CoursesService);
  private readonly api = inject(ApiService);
  protected readonly lessons = inject(DebriefLessons);
  protected readonly book = signal<Logbook | null>(null);
  protected readonly offline = signal(false);
  private readonly standings = signal<SkillStanding[] | null>(null);

  protected readonly skills = computed(() =>
    this.syllabus.skills.map((skill) => ({ ...skill, standing: this.standings()?.find((s) => s.skillId === skill.id) ?? null })),
  );
  private readonly live = inject(LiveService);

  /** Set when the student asks for the first-visit tour again. */
  protected readonly showTour = signal(false);
  protected readonly tourOpen = computed(() => !this.progress.welcomed() || this.showTour());
  protected readonly stageCount = this.syllabus.stages.length;

  protected readonly upcoming = computed(() => {
    const next = this.progress.nextUp();
    if (!next) return [];
    const index = this.syllabus.exercises.indexOf(next);
    return this.syllabus.exercises.slice(index + 1, index + 1 + UPCOMING);
  });

  protected readonly stages = computed(() =>
    this.syllabus.stages.map((s) => {
      const all = this.syllabus.exercises.filter((e) => e.stage === s.number);
      return { ...s, total: all.length, done: all.filter((e) => this.progress.isDone(e.id)).length };
    }),
  );

  /** Only the course on show. The logbook lists every course. */
  protected readonly recent = computed(() =>
    (this.book()?.entries ?? [])
      .filter((entry) => !entry.hidden && entry.courseId === this.syllabus.manifest?.id)
      .map((entry) => ({ attemptId: entry.id, exerciseId: entry.exerciseId, passed: entry.passed, at: entry.startWallMs, title: entry.lesson ?? entry.exerciseId }))
      .sort((a, b) => b.at - a.at)
      .slice(0, RECENT),
  );

  /** The other courses the student has begun. */
  protected readonly otherCourses = computed(() => this.courses.all().filter((c) => c.manifest.id !== this.syllabus.manifest?.id && c.done > 0));

  protected readonly flying = computed(() => {
    const attempt = this.live.state()?.attempt;
    return attempt ? this.syllabus.exerciseById(attempt.exerciseId) : undefined;
  });

  constructor() {
    this.api.logbook().then((b) => this.book.set(b), () => this.offline.set(true));
    this.api.practice().then((s) => this.standings.set(s), () => undefined);
  }

  protected sectionTitle(exercise: Exercise): string {
    return this.syllabus.sectionOf(exercise)?.title ?? '';
  }

  protected hideTour(): void {
    this.progress.markWelcomed();
    this.showTour.set(false);
  }

  protected stageTitle(stage: number): string {
    return this.syllabus.stages.find((s) => s.number === stage)?.title ?? '';
  }

  protected readonly hours = hoursMinutes;
}
