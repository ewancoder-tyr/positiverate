import { Type } from '@angular/core';
import { Routes } from '@angular/router';
import { PageHead } from './page-head';
import { NOT_FOUND, PAGES } from './pages';
import { CoursePage } from './pages/course.page';
import { CreatorsPage } from './pages/creators.page';
import { DocsPage } from './pages/docs.page';
import { DownloadPage } from './pages/download.page';
import { FeaturesPage } from './pages/features.page';
import { HomePage } from './pages/home.page';
import { LimitsPage } from './pages/limits.page';
import { NotFoundPage } from './pages/not-found.page';

const COMPONENTS: Record<string, Type<unknown>> = {
  '': HomePage,
  features: FeaturesPage,
  course: CoursePage,
  docs: DocsPage,
  limits: LimitsPage,
  download: DownloadPage,
  creators: CreatorsPage,
};

const missing: PageHead = { description: 'This page does not exist.', listed: false };

export const routes: Routes = [
  ...PAGES.map((page) => ({
    path: page.path,
    pathMatch: 'full' as const,
    component: COMPONENTS[page.path],
    title: page.title,
    data: { description: page.description } satisfies PageHead,
  })),
  // The missing page has its own address so that the build writes it as a file: the host sends that file,
  // with status 404, for any address the site does not have.
  { path: NOT_FOUND, component: NotFoundPage, title: 'Unable: no such page', data: missing },
  { path: '**', component: NotFoundPage, title: 'Unable: no such page', data: missing },
];
