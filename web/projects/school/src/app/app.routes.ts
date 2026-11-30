import { CanActivateFn, Router, Routes } from '@angular/router';
import { inject } from '@angular/core';
import { SyllabusService } from './syllabus.service';
import { SCHOOL, titled } from 'ui';
import { CONSTRUCTOR_ROUTES } from './authoring';
import { SHOW_THEORY } from './features';
import { AttemptPage } from './pages/attempt.page';
import { CertificatePage } from './pages/certificate.page';
import { ChecklistsPage } from './pages/checklists.page';
import { CourseVoicePage } from './pages/course-voice.page';
import { CoursesPage } from './pages/courses.page';
import { ExercisePage } from './pages/exercise.page';
import { HomePage } from './pages/home.page';
import { LessonGradedPage } from './pages/lesson-graded.page';
import { LessonRecordingsPage } from './pages/lesson-recordings.page';
import { FlyPage } from './pages/fly.page';
import { OverlayPage } from './pages/overlay.page';
import { PracticePage } from './pages/practice.page';
import { FlightPlanPage } from './pages/flight-plan.page';
import { LogbookPage } from './pages/logbook.page';
import { StagePage } from './pages/stage.page';
import { ProfilePage } from './pages/profile.page';
import { ReferencePage } from './pages/reference.page';
import { TheoryListPage, TheoryTopicPage } from './pages/theory.page';
import { WelcomePage } from './pages/welcome.page';

/** Switched off, their addresses are unknown and lead Home. */
const THEORY_ROUTES: Routes = SHOW_THEORY
  ? [
      { path: 'theory', component: TheoryListPage, title: titled('Theory') },
      {
        path: 'theory/:id',
        component: TheoryTopicPage,
        title: (route) => titled(inject(SyllabusService).theory.find((t) => t.id === route.paramMap.get('id'))?.title ?? 'Theory'),
      },
    ]
  : [];

/** With no course installed, Home and the flight plan lead to the Courses page. */
const hasCourse: CanActivateFn = () => {
  const syllabus = inject(SyllabusService);
  return !syllabus.loaded || !!syllabus.manifest || inject(Router).parseUrl('/courses');
};

export const routes: Routes = [
  { path: '', component: HomePage, title: SCHOOL, pathMatch: 'full', canActivate: [hasCourse] },
  { path: 'courses', component: CoursesPage, title: titled('Courses') },
  ...CONSTRUCTOR_ROUTES,
  { path: 'courses/:id/voice', component: CourseVoicePage, title: titled('Voice') },
  { path: 'courses/:id/certificate', component: CertificatePage, title: titled('Certificate') },
  { path: 'plan', component: FlightPlanPage, title: titled('Flight plan'), canActivate: [hasCourse] },
  {
    path: 'plan/:stageNumber',
    component: StagePage,
    title: (route) => titled(inject(SyllabusService).stages.find((s) => String(s.number) === route.paramMap.get('stageNumber'))?.title ?? 'Stage'),
  },
  { path: 'practice', component: PracticePage, title: titled('Precision practice') },
  { path: 'welcome', component: WelcomePage, title: titled('Getting started') },
  {
    path: 'exercises/:id',
    component: ExercisePage,
    title: (route) => titled(inject(SyllabusService).exerciseById(route.paramMap.get('id') ?? '')?.title ?? 'Exercise'),
  },
  { path: 'exercises/:id/graded', component: LessonGradedPage, title: titled('What is graded') },
  { path: 'exercises/:id/recordings', component: LessonRecordingsPage, title: titled('Recordings') },
  ...THEORY_ROUTES,
  { path: 'reference', component: ReferencePage, title: () => titled(inject(SyllabusService).reference?.title ?? 'Reference') },
  { path: 'attempts/:id', component: AttemptPage, title: titled('Debrief') },
  { path: 'checklists', component: ChecklistsPage, title: titled('Checklists') },
  { path: 'fly', component: FlyPage, title: titled('In flight') },
  { path: 'fly/:id', component: FlyPage, title: titled('In flight') },
  { path: 'overlay', component: OverlayPage, title: titled('Overlay') },
  { path: 'overlay/:id', component: OverlayPage, title: titled('Overlay') },
  { path: 'logbook', component: LogbookPage, title: titled('Logbook') },
  { path: 'profile', component: ProfilePage, title: titled('Profile') },
  { path: '**', redirectTo: '' },
];
