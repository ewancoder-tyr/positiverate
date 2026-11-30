import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LessonTrail } from '../components/lesson-trail';
import { LessonTabs } from '../components/lesson-tabs';
import { GradedSteps } from '../components/graded-steps';
import { PageBlocks } from '../components/page-blocks';
import { LessonVariants } from '../components/lesson-variants';
import { SyllabusService } from '../syllabus.service';
import { VariantService } from '../variant.service';

/**
 * What a flown lesson is graded on: every step with its targets, the standards, and the aircraft's numbers it uses.
 * Kept off the lesson page on purpose: none of it must be read before flying.
 */
@Component({
  selector: 'app-lesson-graded',
  host: { class: 'lesson-page' },
  imports: [RouterLink, LessonTrail, GradedSteps, PageBlocks, LessonTabs, LessonVariants],
  template: `
    @if (lesson(); as e) {
      <app-lesson-trail [id]="e.id" />
      <app-lesson-tabs [id]="e.id" />
      <header class="page-head">
        <h1>What is graded</h1>
        <p class="lede">{{ e.title }}. For the curious: you don’t need to read this to fly the lesson. The instructor calls each step, and the overlay shows its targets.</p>
      </header>
      <article class="ex-main">
        @if (e.incomplete) { <p class="gap"><b>Note.</b> {{ e.incomplete }}</p> }
        @if (e.standards.length) {
          <section>
            <h2>Standards</h2>
            <ul class="plain">@for (s of e.standards; track s) { <li>{{ s }}</li> }</ul>
          </section>
        }
        @if (numbers().length) {
          <section>
            <h2>Numbers</h2>
            <dl class="numbers">
              @for (n of numbers(); track n.id) { <div><dt>{{ n.label }}</dt><dd class="mono">{{ n.value }}</dd></div> }
            </dl>
          </section>
        }
        @if (syllabus.block(e.diagram); as shown) { <app-page-blocks [blocks]="[shown]" [panels]="false" /> }
        <app-lesson-variants [lesson]="id()" />
        @if (spec(); as sp) { <app-graded-steps [spec]="sp" /> }
      </article>
    } @else {
      <p class="empty">Unable: no such lesson on the flight plan. <a routerLink="/plan">Back to the flight plan</a></p>
    }
  `,
  styleUrl: './lesson-graded.page.scss',
})
export class LessonGradedPage {
  readonly id = input.required<string>();
  protected readonly syllabus = inject(SyllabusService);

  protected readonly lesson = computed(() => this.syllabus.exerciseById(this.id()));
  private readonly variants = inject(VariantService);
  protected readonly spec = computed(() => this.variants.wayFor(this.id()));
  protected readonly numbers = computed(() => this.syllabus.figures(this.lesson()?.targets ?? []));
}
