import { DatePipe } from '@angular/common';
import { Component, computed, effect, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ControlService } from '../control.service';
import { ProgressService } from '../progress.service';
import { Exercise, SyllabusService } from '../syllabus.service';
import { StageExam } from './stage-exam';
import { CourseCertificate } from './course-certificate';
import { CoursesService } from '../courses.service';

/**
 * The lesson that ends a stage. It is marked done like any lesson, so with locking on nobody passes a stage's end without seeing it.
 * Where the stage has an exam, the lesson is the exam until that is passed or the lesson is marked done without it; only then is the milestone shown.
 */
@Component({
  selector: 'app-milestone-lesson',
  imports: [RouterLink, DatePipe, StageExam, CourseCertificate],
  styleUrl: './milestone-lesson.scss',
  template: `
    @let s = stage();
    @let exam = lesson().exam;
    @if (s.left.length === 0 && exam && !done()) {
      <header class="page-head">
        <p class="eyebrow">Stage {{ s.number }} of {{ stageCount }} · {{ s.title }} · Exam</p>
        <h1>One exam ends the stage</h1>
        <p class="lede">Every lesson of stage {{ s.number }} is done. Pass the exam to complete the stage{{ next() ? ' and open the next one' : '' }}.</p>
      </header>
      <app-stage-exam [examId]="exam" />
      <p class="more"><button type="button" title="Counts the stage as complete without a passed exam, so the next one opens." [disabled]="control.readOnly()" (click)="progress.toggle(lesson().id)">Mark as done</button></p>
    } @else {
    @if (s.left.length === 0) {
      <header class="page-head milestone">
        <p class="eyebrow">Stage {{ s.number }} of {{ stageCount }} complete · {{ s.title }}</p>
        <h1>{{ lesson().title }}</h1>
        <p class="lede">{{ lesson().briefing }}</p>
        <p class="muted small">{{ s.total }} lessons done@if (s.flown) {, {{ s.flown }} of them flown and graded}@if (s.finishedAt; as at) { · finished {{ at | date: 'mediumDate' }}}.</p>
      </header>
      @if (exam) { <app-stage-exam [examId]="exam" [reached]="true" /> }
      <h2>You can now</h2>
    } @else {
      <header class="page-head">
        <p class="eyebrow">Stage {{ s.number }} of {{ stageCount }} · {{ s.total - s.left.length }} of {{ s.total }} lessons done</p>
        <h1>{{ s.title }}</h1>
        <p class="lede">This stage isn’t finished yet. {{ s.left.length }} {{ s.left.length === 1 ? 'lesson is' : 'lessons are' }} still to do.</p>
      </header>
      <h2>Still to do</h2>
      <ul class="left">
        @for (e of s.left; track e.id) {
          <li><a class="inline" [routerLink]="['/exercises', e.id]"><span class="mono">{{ e.code }}</span> {{ e.title }}</a></li>
        }
      </ul>
      @if (exam) { <p class="muted">The stage then ends with an exam on all of it.</p> }
      <h2>When it is finished, you will be able to</h2>
    }

    <ul class="can-do" [class.reached]="s.left.length === 0">
      @for (item of lesson().milestone?.canDo ?? []; track item) { <li>{{ item }}</li> }
    </ul>

    @if (s.left.length === 0) {
      <section class="onward">
        @if (nextStage(); as n) {
          <p class="eyebrow">Next · Stage {{ n.number }}</p>
          <h2>{{ n.title }}</h2>
          <p class="muted">{{ n.summary }}</p>
        } @else if (completed(); as c) {
          <p class="eyebrow">Course complete</p>
          <h2>Congratulations</h2>
          <p class="muted">Every stage of {{ c.manifest.title }} is behind you. Write your name on the certificate. The flight plan keeps all of the course for review.</p>
          <app-course-certificate class="certificate" [course]="c" />
          <a class="ghost print" [routerLink]="['/courses', c.manifest.id, 'certificate']">Open the certificate to print it</a>
        } @else {
          <p class="eyebrow">Last stage</p>
          <h2>That was the last stage</h2>
          <p class="muted">The course is complete once every lesson in it is done. The flight plan shows what is left.</p>
        }
        @if (!exam) {
          <button type="button" class="primary" [class.is-done]="done()" [disabled]="control.readOnly()" (click)="progress.toggle(lesson().id)">
            {{ done() ? '✓ Stage ' + s.number + ' complete' : 'Mark stage ' + s.number + ' complete' }}
          </button>
        }
        @if (!done()) {
          <p class="muted small center">{{ next() ? 'This opens the next stage.' : 'This completes the course.' }}</p>
        } @else if (next(); as n) {
          <a class="primary next-ex" [routerLink]="['/exercises', n.id]">Begin stage {{ n.stage }}: <span class="mono">{{ n.code }}</span> {{ n.title }} →</a>
        } @else {
          <a class="primary next-ex" routerLink="/plan">Back to the flight plan →</a>
        }
      </section>
    }
    }
  `,
})
export class MilestoneLesson {
  readonly lesson = input.required<Exercise>();
  /** The first lesson of the next stage, if there is one. */
  readonly next = input<Exercise>();

  protected readonly progress = inject(ProgressService);
  protected readonly control = inject(ControlService);
  private readonly syllabus = inject(SyllabusService);
  private readonly courses = inject(CoursesService);
  protected readonly stageCount = this.syllabus.stages.length;

  protected readonly done = computed(() => this.progress.isDone(this.lesson().id));
  /** The course on show, once every lesson of it is done: then this last milestone carries its certificate. */
  protected readonly completed = computed(() => {
    const course = this.courses.active();
    return !this.next() && this.done() && course?.completedAt ? course : undefined;
  });

  constructor() {
    // The courses' list says when the course was completed and at what mastery: read it again when this last stage is done.
    effect(() => {
      if (!this.next() && this.done()) this.courses.refresh().catch(() => undefined);
    });
  }

  protected readonly nextStage = computed(() => this.syllabus.stages.find((s) => s.number === this.next()?.stage));

  /** Counted without the milestone itself. */
  protected readonly stage = computed(() => {
    const number = this.lesson().stage;
    const lessons = this.syllabus.exercises.filter((e) => e.stage === number && e.kind !== 'milestone');
    const dates = lessons.map((e) => this.progress.doneAt(e.id)).filter((at): at is string => !!at).sort();
    return {
      number,
      title: this.syllabus.stageTitle(number) ?? '',
      total: lessons.length,
      flown: lessons.filter((e) => e.kind === 'effect' || e.kind === 'maneuver').length,
      left: lessons.filter((e) => !this.progress.isDone(e.id)),
      finishedAt: dates.at(-1),
    };
  });
}
