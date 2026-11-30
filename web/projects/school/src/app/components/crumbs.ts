import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SyllabusService } from '../syllabus.service';

/** Without a link it is the page itself, or a name that leads nowhere. */
export interface Crumb {
  label: string;
  link?: string | (string | number)[];
  /** The part of the linked page to scroll to. */
  fragment?: string;
  /** Set in the fixed-width face, as lesson numbers are. */
  mono?: boolean;
}

@Component({
  selector: 'app-crumbs',
  imports: [RouterLink],
  host: { class: 'crumbs', role: 'navigation', 'aria-label': 'Breadcrumb' },
  template: `
    @for (c of trail(); track $index; let last = $last) {
      @if (c.link) { <a [routerLink]="c.link" [fragment]="c.fragment">{{ c.label }}</a> } @else { <span [class.mono]="c.mono">{{ c.label }}</span> }
      @if (!last) { <span aria-hidden="true">›</span> }
    }
  `,
})
export class Crumbs {
  readonly trail = input.required<Crumb[]>();
}

/**
 * A practice lesson is in no stage, so its trail is Practice and the lesson.
 * The trail is the same on the lesson and on its tabs, so nothing above them moves from one to the next.
 */
export function lessonTrail(syllabus: SyllabusService, lessonId: string): Crumb[] {
  const lesson = syllabus.exerciseById(lessonId);
  const stage = syllabus.placeOf(lessonId);
  if (!lesson || !stage) return [];
  if (syllabus.isPractice(lessonId)) return [{ label: stage.listLabel, link: stage.listPath, fragment: 'ex-' + lesson.id }, { label: lesson.title }];
  return [
    { label: 'Flight plan', link: '/plan' },
    { label: stage.listLabel, link: stage.listPath, fragment: 'ex-' + lesson.id },
    { label: `${lesson.code} ${lesson.title}` },
  ];
}
