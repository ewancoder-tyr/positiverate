import { ViewportScroller } from '@angular/common';
import { Component, ElementRef, afterNextRender, computed, effect, inject, untracked, viewChild } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { ControlService } from './control.service';
import { FlyPipService } from './fly-pip.service';
import { InstructorVoice } from './instructor-voice.service';
import { LiveService } from './live.service';
import { ProgressService } from './progress.service';
import { SyllabusService } from './syllabus.service';
import { SHOW_THEORY } from './features';
import { ReportProblem } from './components/report-problem';
import { WipMark } from './components/wip-mark';

const ANCHOR_OFFSET_PX = 160;

/** Practice, Checklists, and Reference show only when the course has them. */
function sectionsOf(course: SyllabusService) {
  return [
    { id: '', label: 'Home' },
    { id: 'plan', label: 'Flight plan' },
    ...(course.skills.length ? [{ id: 'practice', label: 'Practice' }] : []),
    ...(SHOW_THEORY ? [{ id: 'theory', label: 'Theory' }] : []),
    ...(course.checklists ? [{ id: 'checklists', label: 'Checklists' }] : []),
    { id: 'logbook', label: 'Logbook' },
    ...(course.reference ? [{ id: 'reference', label: 'Reference' }] : []),
    { id: 'profile', label: 'Profile' },
  ];
}

@Component({
  selector: 'app-root',
  styleUrl: './app.scss',
  imports: [RouterOutlet, RouterLink, WipMark, ReportProblem],
  template: `
    @if (!bare()) {
    <header class="topbar no-print">
      <div class="topbar-inner">
        <a class="brand" routerLink="/">Positive <b>Rate</b></a>
        @if (course; as c) { <a class="course-switch" routerLink="/courses" [class.active]="section() === 'courses'" title="The course you are taking. Press to see your courses or take another.">{{ c }}@if (unfinished) { <app-wip-mark /> } <span aria-hidden="true">▾</span></a> }
        <nav aria-label="Main">
          @for (s of sections; track s.id) {
            <a [routerLink]="'/' + s.id" [class.active]="section() === s.id" [attr.aria-current]="section() === s.id ? 'page' : null">{{ s.label }}</a>
          }
        </nav>
        @if (control.readOnly()) {
          <span class="control watching" [title]="'The controls are with ' + control.holder() + '. This device can’t start an exercise, reposition the aircraft, or change anything until they are given back there.'">Read-only</span>
        } @else if (control.mine()) {
          <button type="button" class="control mine" title="This is the only device that can start an exercise, reposition the aircraft, or change anything. Press to let the others do so again." (click)="control.release()">In control · Release</button>
        } @else {
          <button type="button" class="control" title="Make this the only device that can start an exercise, reposition the aircraft, or change anything. The others only watch until you give the controls back." (click)="control.take()">Take control</button>
        }
        <a class="count mono" routerLink="/plan" title="Main course exercises done">{{ progress.doneCount() }}/{{ progress.total }}</a>
      </div>
      @if (progress.problem(); as problem) { <p class="notice small" role="alert">{{ problem }}</p> }
    </header>
    }
    <main [class.bare]="bare()"><router-outlet /></main>
    @if (!bare()) { <footer class="no-print"><app-report-problem /></footer> }
    <!-- The overlay's video must stay in the DOM while the browser floats it, so it is here and not in a page that can be left. -->
    <aside class="pip-dock no-print" [class.on]="pip.on()" [class.floating]="pip.floating()" aria-label="Overlay">
      <video #pipVideo muted playsinline></video>
      @if (pip.on()) {
        @if (!pip.canAsk) { <p class="small">Press the picture-in-picture button on this video, or right-click it and choose Watch in Picture-in-Picture.</p> }
        @if (pip.problem(); as p) { <p class="small problem">{{ p }}</p> }
        <button type="button" class="control" (click)="pip.close()">Close the overlay</button>
      }
    </aside>
  `,
})
export class App {
  protected readonly progress = inject(ProgressService);
  protected readonly control = inject(ControlService);
  protected readonly pip = inject(FlyPipService);
  private readonly pipVideo = viewChild.required<ElementRef<HTMLVideoElement>>('pipVideo');
  private readonly live = inject(LiveService);
  private readonly voice = inject(InstructorVoice);
  protected readonly sections = sectionsOf(inject(SyllabusService));
  protected readonly course = inject(SyllabusService).manifest?.title;
  protected readonly unfinished = !!inject(SyllabusService).manifest?.unfinished;
  private readonly router = inject(Router);
  private readonly syllabus = inject(SyllabusService);
  private readonly url = toSignal(
    this.router.events.pipe(filter((e) => e instanceof NavigationEnd), map((e) => e.urlAfterRedirects)),
    { initialValue: this.router.url },
  );

  constructor() {
    // Anchor links land clear of the top bar, with some of the list above.
    inject(ViewportScroller).setOffset([0, ANCHOR_OFFSET_PX]);
    afterNextRender(() => this.pip.attach(this.pipVideo().nativeElement));
    // Heard on every page, so a flight started on one device speaks on another.
    effect(() => {
      const state = this.live.state();
      if (state) untracked(() => this.voice.hear(state.flightId, state.prompts ?? [], state.press ?? 0, state.attempt?.courseId));
    });
  }

  /** The in-flight view and the overlay's tab show without the top bar. */
  protected readonly bare = computed(() => this.section() === 'fly' || this.section() === 'overlay');

  /** A lesson and its debriefs belong to the flight plan, a practice lesson to Practice. */
  protected readonly section = computed(() => {
    const [, first = '', second = ''] = this.url().split(/[?#]/)[0].split('/');
    if (first === 'exercises') return this.syllabus.isPractice(second) ? 'practice' : 'plan';
    if (first === 'attempts') return 'plan';
    if (first === 'welcome') return '';
    return first;
  });
}
