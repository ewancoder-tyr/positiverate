import { inject } from '@angular/core';
import { Routes } from '@angular/router';
import { AUTHORING_HOST, AuthoringHost } from 'authoring';
import { titled } from 'ui';
import { SHOW_CONSTRUCTOR } from './features';
import { ProgressService } from './progress.service';

/** The only place the school knows the course constructor. The library (`web/projects/authoring`) is loaded only when its pages are opened. */
export const CONSTRUCTOR_ROUTES: Routes = SHOW_CONSTRUCTOR
  ? [
      {
        path: 'authoring',
        title: titled('Make a course'),
        providers: [
          {
            provide: AUTHORING_HOST,
            useFactory: (): AuthoringHost => {
              const progress = inject(ProgressService);
              return { api: '/api/authoring', engine: '/api/engine', back: { label: 'Courses', link: '/courses' }, openCourse: (courseId) => progress.chooseCourse(courseId) };
            },
          },
        ],
        loadChildren: () => import('authoring').then((m) => m.AUTHORING_ROUTES),
      },
    ]
  : [];
