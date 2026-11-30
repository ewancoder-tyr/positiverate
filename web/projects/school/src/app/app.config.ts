import { ApplicationConfig, inject, provideAppInitializer, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withComponentInputBinding, withInMemoryScrolling } from '@angular/router';
import { ApiService } from './api.service';
import { CoursesService } from './courses.service';
import { useFields } from './data/goals';
import { routes } from './app.routes';
import { ProgressService } from './progress.service';
import { SyllabusService } from './syllabus.service';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    // Every page needs the course and the student's progress from the start.
    provideAppInitializer(async () => {
      const [courses, syllabus, progress, api] = [inject(CoursesService), inject(SyllabusService), inject(ProgressService), inject(ApiService)];
      // Everything else is read from the active course.
      await courses.load();
      await Promise.all([syllabus.load(api), progress.load(), api.engine().then((engine) => useFields(engine.fields), () => undefined)]);
    }),
    provideRouter(routes, withComponentInputBinding(), withInMemoryScrolling({ scrollPositionRestoration: 'enabled', anchorScrolling: 'enabled' })),
  ],
};
