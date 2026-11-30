import { Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

/** On a recording's debrief a fourth tab, Debrief, is the open one. The row sits in the same place on each of the lesson's pages. */
@Component({
  selector: 'app-lesson-tabs',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="lesson-tabs" aria-label="Pages of this lesson">
      <a [routerLink]="['/exercises', id()]" routerLinkActive="active" ariaCurrentWhenActive="page" [routerLinkActiveOptions]="{ exact: true }">Fly the lesson</a>
      <a [routerLink]="['/exercises', id(), 'graded']" routerLinkActive="active" ariaCurrentWhenActive="page">What is graded</a>
      <a [routerLink]="['/exercises', id(), 'recordings']" routerLinkActive="active" ariaCurrentWhenActive="page">Recordings</a>
      @if (debrief(); as d) { <a [routerLink]="['/attempts', d]" class="active" aria-current="page">Debrief</a> }
    </nav>
  `,
  styleUrl: './lesson-tabs.scss',
})
export class LessonTabs {
  readonly id = input.required<string>();
  /** The id of the recording whose debrief is on show, on that page only. */
  readonly debrief = input<string>();
}
