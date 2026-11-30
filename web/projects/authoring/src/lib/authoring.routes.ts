import { Routes } from '@angular/router';
import { AuthoringApi } from './authoring-api';
import { AuthoringHomePage } from './authoring-home.page';
import { DraftFilePage } from './draft-file.page';
import { DraftPage } from './draft.page';
import { LessonPage } from './lesson.page';

/** Mounted by a host under any address. */
export const AUTHORING_ROUTES: Routes = [
  {
    path: '',
    providers: [AuthoringApi],
    children: [
      { path: '', component: AuthoringHomePage, pathMatch: 'full' },
      { path: ':id', component: DraftPage },
      { path: ':id/file', component: DraftFilePage },
      { path: ':id/lesson/:lesson', component: LessonPage },
    ],
  },
];
