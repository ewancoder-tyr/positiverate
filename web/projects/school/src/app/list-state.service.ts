import { Injectable, signal } from '@angular/core';
import { LessonKind as ExerciseKind } from './api/contracts';
import { CourseSort } from './course-arrange';

export type PlanKind = 'all' | ExerciseKind;

export const KIND_LABELS: Record<ExerciseKind, string> = {
  effect: 'Demonstration',
  maneuver: 'Maneuver',
  ground: 'Ground practice',
  drill: 'Knowledge check',
  study: 'Read and watch',
  milestone: 'Milestone',
};

/** A milestone that is reached by passing an exam. */
export const EXAM_LABEL = 'Exam';

/** Filters of the lists. They outlive the pages, so going back to a list restores it and its scroll position. */
@Injectable({ providedIn: 'root' })
export class ListState {
  readonly planKind = signal<PlanKind>('all');
  readonly planHideDone = signal(false);
  readonly coursesQuery = signal('');
  readonly coursesSort = signal<CourseSort>('default');
}
