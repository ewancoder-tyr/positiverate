import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AttemptHistory } from '../components/attempt-history';
import { LessonTrail } from '../components/lesson-trail';
import { LessonTabs } from '../components/lesson-tabs';
import { inParts, partsOf } from '../components/parts';
import { PastAttempts } from '../components/past-attempts';
import { LessonVariants } from '../components/lesson-variants';
import { SyllabusService } from '../syllabus.service';
import { VariantService } from '../variant.service';

/** The student's recordings of one lesson, each with its debrief, and all of them side by side in charts. */
@Component({
  selector: 'app-lesson-recordings',
  host: { class: 'lesson-page' },
  imports: [RouterLink, LessonTrail, PastAttempts, AttemptHistory, LessonTabs, LessonVariants],
  template: `
    @if (lesson(); as e) {
      <app-lesson-trail [id]="e.id" />
      <app-lesson-tabs [id]="e.id" />
      <header class="page-head">
        <h1>Recordings</h1>
        <p class="lede">{{ e.title }}. Press a recording to open its debrief.</p>
      </header>
      <app-lesson-variants [lesson]="id()" />
      @if (spec(); as sp) {
        <article class="ex-main">
          <section><app-past-attempts [exerciseId]="sp.exerciseId" [partIds]="partIds()" /></section>
          <app-attempt-history [spec]="sp" />
        </article>
      }
    } @else {
      <p class="empty">Unable: no such lesson on the flight plan. <a routerLink="/plan">Back to the flight plan</a></p>
    }
  `,
})
export class LessonRecordingsPage {
  readonly id = input.required<string>();
  private readonly syllabus = inject(SyllabusService);

  protected readonly lesson = computed(() => this.syllabus.exerciseById(this.id()));
  private readonly variants = inject(VariantService);
  protected readonly spec = computed(() => this.variants.wayFor(this.id()));
  protected readonly partIds = computed(() => {
    const spec = this.spec();
    return spec && inParts(spec) ? partsOf(spec).map((p) => p.id) : [];
  });
}
