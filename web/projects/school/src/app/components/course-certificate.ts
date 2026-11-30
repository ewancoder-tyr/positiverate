import { DatePipe } from '@angular/common';
import { Component, computed, inject, input } from '@angular/core';
import { SCHOOL } from 'ui';
import { CourseSummary } from '../api/contracts';
import { ControlService } from '../control.service';
import { LEVELS, TOP_LEVEL, masteryTitle } from '../mastery';
import { ProgressService } from '../progress.service';
import { CourseSeal } from './course-seal';
import { WipMark } from './wip-mark';

/**
 * The mastery shown is that of the weakest flown lesson. The name is typed on the certificate and kept with the student's preferences,
 * so every certificate carries it.
 */
@Component({
  selector: 'app-course-certificate',
  imports: [DatePipe, CourseSeal, WipMark],
  styleUrl: './course-certificate.scss',
  template: `
    @let c = course();
    <article class="certificate" [class.captain]="mastery()?.captain">
      <p class="school">{{ school }}</p>
      <h2>Certificate of completion</h2>
      <app-course-seal class="seal" [stars]="mastery()?.level ?? null" [captain]="!!mastery()?.captain" />
      <p class="line">This certifies that</p>
      <input
        class="name"
        aria-label="Your name on the certificate"
        type="text"
        maxlength="60"
        placeholder="Your name"
        autocomplete="name"
        [value]="progress.pilotName()"
        [readOnly]="control.readOnly()"
        (change)="progress.setPilotName(name.value)"
        (keydown.enter)="name.blur()"
        #name
      />
      <p class="line">has completed every stage of</p>
      <h3 class="course">{{ c.manifest.title }}@if (c.manifest.unfinished) { <app-wip-mark /> }</h3>
      <p class="facts mono small">{{ c.manifest.aircraft }} · {{ c.stages }} {{ c.stages === 1 ? 'stage' : 'stages' }} · {{ c.lessons }} lessons</p>
      @if (mastery(); as m) {
        <p class="mastery">
          <span class="title" [class.captain]="m.captain">{{ title() }}</span>
          <span class="muted small">{{ m.captain ? 'Every flown lesson passed flawlessly at the top level' : 'Mastery level ' + m.level + ' of ' + top + ' in every flown lesson' }}</span>
        </p>
      }
      <footer>
        <span><span class="eyebrow">Completed</span> {{ c.completedAt | date: 'd MMMM y' }}</span>
        <span class="muted small">Flown in X-Plane. Not an FAA pilot certificate.</span>
      </footer>
    </article>
  `,
})
export class CourseCertificate {
  readonly course = input.required<CourseSummary>();

  protected readonly progress = inject(ProgressService);
  protected readonly control = inject(ControlService);
  protected readonly school = SCHOOL;
  protected readonly top = TOP_LEVEL;

  /** Null when the student has hidden the levels, and below a pass: the course is complete, but a lesson in it was ticked by hand. */
  protected readonly mastery = computed(() => {
    const m = this.course().mastery;
    return m && m.level >= 1 && !this.progress.hideMastery() ? m : null;
  });
  protected readonly title = computed(() => {
    const m = this.mastery();
    return m ? masteryTitle(m) : LEVELS[1].title;
  });
}
