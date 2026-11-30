import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { CourseCertificate } from '../components/course-certificate';
import { Crumbs } from '../components/crumbs';
import { CoursesService } from '../courses.service';

/** On its own page so that it prints alone. Any installed course, not only the one being taken. */
@Component({
  selector: 'app-certificate',
  imports: [RouterLink, Crumbs, CourseCertificate],
  styleUrl: './certificate.page.scss',
  template: `
    <app-crumbs class="no-print" [trail]="[{ label: 'Courses', link: '/courses' }, { label: course()?.manifest?.title ?? id() }, { label: 'Certificate' }]" />
    @if (course(); as c) {
      @if (c.completedAt) {
        <app-course-certificate [course]="c" />
        <p class="actions no-print">
          <button type="button" class="primary" (click)="print()">Print</button>
          <a class="ghost" routerLink="/courses">Back to the courses</a>
        </p>
      } @else {
        <p class="empty">Unable: {{ c.manifest.title }} is not complete yet. {{ c.lessons - c.done }} {{ c.lessons - c.done === 1 ? 'lesson is' : 'lessons are' }} still to do.</p>
      }
    } @else if (courses.all().length) {
      <p class="empty">Unable: no such course is installed.</p>
    }
  `,
})
export class CertificatePage {
  readonly id = input.required<string>();

  protected readonly courses = inject(CoursesService);
  protected readonly course = computed(() => this.courses.all().find((c) => c.manifest.id === this.id()));

  constructor() {
    // The date and the mastery are as fresh as the visit.
    this.courses.refresh().catch(() => undefined);
  }

  protected print(): void {
    window.print();
  }
}
