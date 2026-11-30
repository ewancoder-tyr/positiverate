import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService, LogEntry, LogTotals, Logbook, RequirementProgress } from '../api.service';
import { CoursesService } from '../courses.service';
import { hoursMinutes } from '../format';
import { DebriefLessons } from '../debrief-lessons.service';
import { WipMark } from '../components/wip-mark';

@Component({
  selector: 'app-logbook',
  styleUrl: './logbook.page.scss',
  imports: [DatePipe, RouterLink, WipMark],
  template: `
    <header class="page-head">
      <h1>Logbook</h1>
      <p class="lede">Filled in from your recordings: the time from beginning an exercise to ending it. Paused and accelerated time doesn’t count.</p>
    </header>

    @if (book(); as b) {
      @if (courses().length > 1) {
        <div class="choice log-courses" role="group" aria-label="Whose time is shown">
          <button type="button" [class.on]="!course()" (click)="course.set('')">All courses</button>
          @for (c of courses(); track c.id) { <button type="button" [class.on]="course() === c.id" (click)="course.set(c.id)">{{ c.title }}@if (c.unfinished) { <app-wip-mark /> }</button> }
        </div>
      }
      @let t = totals();
      <div class="stats ruled log-stats">
        <div><span class="eyebrow">Total time</span><b class="mono">{{ hours(t.seconds) }}</b></div>
        <div><span class="eyebrow">Flights</span><b class="mono">{{ t.flights }}</b></div>
        <div><span class="eyebrow">Landings</span><b class="mono">{{ t.landings }}</b></div>
        <div><span class="eyebrow">Airports</span><b class="mono">{{ t.airports }}</b></div>
      </div>

      @if (requirements(); as r) {
        <section class="panel log-progress">
          <h2>{{ r.title ? 'Toward the requirements of ' + r.title : 'Toward the requirements' }}</h2>
          <p class="muted small">{{ r.title ? 'Counted from your flying in this course.' : 'Counted from all your flying.' }}</p>
          @for (item of r.items; track item.id) {
            <div class="requirement">
              <div class="log-progress-head">
                <span>{{ item.label }}@if (item.source) { <span class="muted small"> · {{ item.source }}</span> }</span>
                <span class="mono small">{{ item.done }} of {{ item.required }} {{ item.unit }}</span>
              </div>
              <div class="bar" role="progressbar" [attr.aria-valuenow]="percent(item)" aria-valuemin="0" aria-valuemax="100" [attr.aria-label]="item.label"><i [style.width.%]="percent(item)"></i></div>
              @if (item.note) { <p class="muted small">{{ item.note }}</p> }
            </div>
          }
          <p class="muted small">For fun, and it doesn’t lock anything.</p>
        </section>
      }

      <section class="panel log-progress">
        <p class="muted small">Time logged here is home simulator time and does not count toward a pilot certificate.</p>
        <div class="log-split">
          @if (t.perAircraft.length) {
            <div>
              <h3 class="eyebrow">By aircraft</h3>
              <ul class="per-aircraft small">
                @for (a of t.perAircraft; track a.aircraft) { <li><span>{{ a.aircraft }}</span> <span class="mono">{{ hours(a.seconds) }}</span></li> }
              </ul>
            </div>
          }
          @if (!course() && b.totals.perCourse.length) {
            <div>
              <h3 class="eyebrow">By course</h3>
              <ul class="per-aircraft small">
                @for (c of b.totals.perCourse; track c.courseId) { <li><span>{{ titleOf(c.courseId) }}</span> <span class="mono">{{ hours(c.seconds) }}</span></li> }
              </ul>
            </div>
          }
        </div>
      </section>

      @if (shown().length) {
        <div class="table-scroll log-scroll">
          <table class="log-table">
            <thead><tr><th>Date</th><th>Aircraft</th><th>From</th><th>To</th><th>Time</th><th>Landings</th>@if (courses().length > 1 && !course()) { <th>Course</th> }<th>Lesson</th><th aria-label="Count toward the totals"></th></tr></thead>
            <tbody>
              @for (e of shown(); track e.id) {
                <tr [class.is-hidden]="e.hidden">
                  <th scope="row" class="mono">{{ e.startWallMs | date: 'd MMM y, HH:mm' }}</th>
                  <td class="name">{{ e.aircraft }}</td>
                  <td class="mono">{{ e.departure ?? '–' }}</td>
                  <td class="mono">{{ e.endedInAir ? 'In the air' : (e.arrival ?? '–') }}</td>
                  <td class="mono">
                    {{ hours(e.seconds) }}
                    @if (e.pausedSeconds > 0 || e.acceleratedSeconds > 0) { <span class="muted small block">{{ excluded(e) }}</span> }
                  </td>
                  <td class="mono">{{ e.landings }}</td>
                  @if (courses().length > 1 && !course()) { <td class="name small">{{ titleOf(e.courseId) }}</td> }
                  <td>
                    <a class="log-ex small" [routerLink]="['/attempts', e.id]" (click)="lessons.remember(e.id, e.exerciseId)" [class.pass]="e.passed">{{ e.passed ? '✓' : '✗' }} {{ e.lesson ?? e.exerciseId }}</a>
                  </td>
                  <td><button type="button" class="waive" (click)="toggle(e)">{{ e.hidden ? 'Count it' : 'Don’t count' }}</button></td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      } @else {
        <p class="empty muted">{{ course() ? 'Nothing logged in this course yet.' : 'Nothing logged yet. Record an exercise and it will appear here.' }}</p>
      }
    } @else {
      <p class="empty muted">{{ error() ?? 'Reading your recordings. The first time can take a few seconds.' }}</p>
    }
  `,
})
export class LogbookPage {
  private readonly api = inject(ApiService);
  protected readonly lessons = inject(DebriefLessons);
  protected readonly book = signal<Logbook | null>(null);
  protected readonly error = signal<string | null>(null);
  private readonly installed = inject(CoursesService);
  /** Empty for every course together. */
  protected readonly course = signal('');
  /** The installed courses, and any other the logbook has time in. */
  protected readonly courses = computed(() => {
    const known = this.installed.all().map((c) => ({ id: c.manifest.id, title: c.manifest.title, unfinished: !!c.manifest.unfinished }));
    const gone = (this.book()?.totals.perCourse ?? []).filter((c) => !known.some((k) => k.id === c.courseId)).map((c) => ({ id: c.courseId, title: c.title ?? c.courseId, unfinished: false }));
    return [...known, ...gone];
  });
  protected readonly shown = computed(() => (this.book()?.entries ?? []).filter((e) => !this.course() || e.courseId === this.course()));
  /** The server's totals for every course; for one course, the sum of its lines that count. */
  protected readonly totals = computed<LogTotals>(() => {
    const all = this.book()!.totals;
    if (!this.course()) return all;
    const counted = this.shown().filter((e) => !e.hidden);
    const sum = (of: (e: LogEntry) => number) => counted.reduce((n, e) => n + of(e), 0);
    const aircraft = [...new Set(counted.map((e) => e.aircraft))];
    return {
      seconds: sum((e) => e.seconds),
      airborneSeconds: sum((e) => e.airborneSeconds),
      landings: sum((e) => e.landings),
      flights: new Set(counted.map((e) => e.flightId)).size,
      airports: new Set(counted.flatMap((e) => [e.departure, e.arrival]).filter((a) => !!a)).size,
      perAircraft: aircraft.map((a) => ({ aircraft: a, seconds: sum((e) => (e.aircraft === a ? e.seconds : 0)) })).sort((a, b) => b.seconds - a.seconds),
      perCourse: all.perCourse.filter((c) => c.courseId === this.course()),
    };
  });
  /**
   * With no course chosen: every different requirement of the courses once, counted from all the flying.
   * With a course chosen: what that course asks, counted from the flying in it. Null when nothing is asked.
   */
  protected readonly requirements = computed<{ title: string; items: RequirementProgress[] } | null>(() => {
    const book = this.book();
    if (!book) return null;
    if (!this.course()) return book.requirements.length ? { title: '', items: book.requirements } : null;
    const own = book.perCourse.find((r) => r.courseId === this.course());
    return own ? { title: own.title, items: own.items } : null;
  });

  protected percent(item: RequirementProgress): number {
    return Math.min(100, Math.round((item.done / item.required) * 100));
  }

  protected titleOf(courseId: string): string {
    return this.courses().find((c) => c.id === courseId)?.title ?? courseId;
  }

  constructor() {
    void this.load();
  }

  private async load(): Promise<void> {
    try {
      this.book.set(await this.api.logbook());
    } catch {
      this.error.set('The server isn’t running, so the logbook can’t be read right now.');
    }
  }

  protected readonly hours = hoursMinutes;

  protected excluded(e: LogEntry): string {
    return `${Math.round((e.pausedSeconds + e.acceleratedSeconds) / 60)} min left out`;
  }

  protected async toggle(e: LogEntry): Promise<void> {
    await this.api.setLogHidden(e.id, !e.hidden);
    await this.load();
  }
}
