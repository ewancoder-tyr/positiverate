import { Component, computed, inject, input } from '@angular/core';
import { SyllabusService } from '../syllabus.service';
import { Crumbs, lessonTrail } from './crumbs';

/** The trail stays short ("Stage 1"), so the names of the stage and the section are shown under it. */
@Component({
  selector: 'app-lesson-trail',
  imports: [Crumbs],
  template: `
    <app-crumbs [trail]="trail()" />
    @if (where(); as w) {
      <p class="where">{{ w.stage }}@if (w.section) { <span aria-hidden="true"> · </span>{{ w.section }} }</p>
    }
  `,
  styleUrl: './lesson-trail.scss',
})
export class LessonTrail {
  readonly id = input.required<string>();
  private readonly syllabus = inject(SyllabusService);

  protected readonly trail = computed(() => lessonTrail(this.syllabus, this.id()));
  protected readonly where = computed(() => {
    const lesson = this.syllabus.exerciseById(this.id());
    const skill = this.syllabus.skillOf(lesson);
    if (skill) return { stage: 'Precision practice', section: skill.title };
    const stage = lesson && this.syllabus.stageTitle(lesson.stage);
    return stage ? { stage, section: this.syllabus.sectionOf(lesson)?.title } : null;
  });
}
