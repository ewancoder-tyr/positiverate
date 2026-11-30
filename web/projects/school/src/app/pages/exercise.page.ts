import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LessonTrail } from '../components/lesson-trail';
import { LessonFlight } from '../components/lesson-flight';
import { LessonReading } from '../components/lesson-reading';
import { LessonTabs } from '../components/lesson-tabs';
import { LessonVariants } from '../components/lesson-variants';
import { MilestoneLesson } from '../components/milestone-lesson';
import { ControlService } from '../control.service';
import { LiveService } from '../live.service';
import { SyllabusService } from '../syllabus.service';
import { ProgressService } from '../progress.service';
import { VariantService } from '../variant.service';

/**
 * One lesson. A flown lesson shows its short briefing and the way to begin, then only the step being flown;
 * what is graded and the past recordings are separate pages, under the tabs.
 * A lesson that isn't flown is ticked by hand (`lesson-reading`), and a milestone closes its stage.
 */
@Component({
  selector: 'app-exercise',
  host: { class: 'lesson-page' },
  styleUrl: './exercise.page.scss',
  imports: [RouterLink, LessonFlight, LessonReading, LessonTabs, LessonTrail, LessonVariants, MilestoneLesson],
  template: `
    @if (locked()) {
      <p class="empty">This exercise opens when the earlier ones are done.@if (progress.nextUp(); as n) { Your next exercise is <a [routerLink]="['/exercises', n.id]"><span class="mono">{{ n.code }}</span> {{ n.title }}</a>. } To open everything, <a routerLink="/profile">turn off locking in your profile</a>. <a [routerLink]="place()?.listPath ?? '/plan'" [fragment]="'ex-' + id()">Back to the stage</a></p>
    } @else if (exercise(); as e) {
      <app-lesson-trail [id]="e.id" />
      @if (e.milestone) {
        <div class="lesson-col"><app-milestone-lesson [lesson]="e" [next]="next()" /></div>
      } @else {
        @if (spec() && !recording()) { <app-lesson-tabs [id]="e.id" /> }
        <div class="lesson-col">
          @if (recording()) {
            <p class="flying-title muted">{{ e.title }}</p>
          } @else {
            <header class="ex-head">
              <h1>{{ e.title }}@if (done()) { <span class="done-mark" title="Done"> ✓</span> }</h1>
              <p class="lede">{{ e.tagline }}</p>
              @if (spec() && e.briefing) {
                <div class="briefing">
                  <span class="eyebrow">Briefing</span>
                  <p>{{ e.briefing }}</p>
                </div>
              }
            </header>
          }
          @if (spec(); as sp) {
            @if (!recording()) { <app-lesson-variants [lesson]="e.id" /> }
            <app-lesson-flight [spec]="sp" [setup]="e.setup" />
            @if (!recording() && !done()) {
              <p class="more"><button type="button" title="Counts the lesson as done without a passed recording, so the next one opens." [disabled]="control.readOnly()" (click)="progress.toggle(e.id)">Mark as done</button></p>
            }
          } @else {
            <app-lesson-reading [lesson]="e" [next]="next()" />
          }
        </div>
      }

      @if (!recording()) {
        <nav class="pager">
          @if (prev(); as p) { <a [routerLink]="['/exercises', p.id]">← <span class="mono">{{ p.code }}</span> {{ p.title }}</a> } @else { <span></span> }
          @if (next(); as n) {
            @if (nextLocked()) {
              <span title="Opens when this exercise is done"><span class="mono">{{ n.code }}</span> {{ n.title }} <span class="chip">Locked</span></span>
            } @else {
              <a [routerLink]="['/exercises', n.id]"><span class="mono">{{ n.code }}</span> {{ n.title }} →</a>
            }
          }
        </nav>
      }
    } @else {
      <p class="empty">Unable: no such lesson on the flight plan. <a routerLink="/plan">Back to the flight plan</a></p>
    }
  `,
})
export class ExercisePage {
  readonly id = input.required<string>();
  protected readonly progress = inject(ProgressService);
  protected readonly control = inject(ControlService);
  private readonly live = inject(LiveService);
  private readonly syllabus = inject(SyllabusService);
  private readonly variants = inject(VariantService);

  protected readonly exercise = computed(() => this.syllabus.exerciseById(this.id()));
  protected readonly place = computed(() => this.syllabus.placeOf(this.id()));
  protected readonly prev = computed(() => this.place()?.prev);
  protected readonly next = computed(() => this.place()?.next);
  protected readonly nextLocked = computed(() => {
    const next = this.next();
    return !!next && this.progress.isLocked(next.id);
  });
  protected readonly locked = computed(() => !!this.exercise() && this.progress.isLocked(this.id()));
  /** The lesson's exercise being recorded, whichever way it is flown. */
  private readonly recorded = computed(() => {
    const exerciseId = this.live.state()?.attempt?.exerciseId;
    return exerciseId && this.syllabus.lessonOf(exerciseId) === this.id() ? this.syllabus.spec(exerciseId) : undefined;
  });
  protected readonly spec = computed(() => this.recorded() ?? this.variants.wayFor(this.id()));
  protected readonly done = computed(() => this.progress.isDone(this.id()));
  /** The page then shows the step being flown and nothing else. */
  protected readonly recording = computed(() => !!this.recorded());
}
