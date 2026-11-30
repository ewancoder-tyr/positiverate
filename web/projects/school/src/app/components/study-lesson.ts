import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { LessonStudy } from '../api.service';
import { ProgressService } from '../progress.service';
import { SyllabusService } from '../syllabus.service';

@Component({
  selector: 'app-study-lesson',
  imports: [RouterLink],
  template: `
    <section class="study">
      <h2>{{ study().source }}</h2>
      <p><b>{{ study().title }}</b></p>
      <ul class="study-links">
        @for (l of study().links; track l.url) {
          <li><a [href]="l.url" target="_blank" rel="noopener">{{ l.label }} ↗</a>@if (l.note) { <span class="muted small">{{ l.note }}</span> }</li>
        }
      </ul>
    </section>
    <section>
      <h2>{{ study().lookForTitle ?? 'What to look for' }}</h2>
      <ul class="plain">
        @for (x of study().lookFor; track x) { <li>{{ x }}</li> }
      </ul>
    </section>
    <section>
      <h2>Then fly it here</h2>
      <p class="muted small">These lessons build on it, in this order. Other lessons of ours may come in between.</p>
      <ol class="steps then">
        @for (l of then(); track l.id) {
          <li [class.done]="progress.isDone(l.id)"><a class="inline" [routerLink]="['/exercises', l.id]"><span class="mono">{{ l.stage }}.{{ l.code }}</span> {{ l.title }}</a>@if (progress.isDone(l.id)) { <span class="small"> ✓</span> }</li>
        }
      </ol>
    </section>
  `,
  styleUrl: './study-lesson.scss',
})
export class StudyLesson {
  readonly study = input.required<LessonStudy>();

  private readonly syllabus = inject(SyllabusService);
  protected readonly progress = inject(ProgressService);

  /** The lessons this one prepares for. */
  protected readonly then = computed(() => this.study().then.flatMap((id) => this.syllabus.exerciseById(id) ?? []));
}
