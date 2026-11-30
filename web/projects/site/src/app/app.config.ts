import { ApplicationConfig } from '@angular/core';
import { provideClientHydration } from '@angular/platform-browser';
import { TitleStrategy, provideRouter, withInMemoryScrolling } from '@angular/router';
import { routes } from './app.routes';
import { PageHeadStrategy } from './page-head';

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(routes, withInMemoryScrolling({ anchorScrolling: 'enabled', scrollPositionRestoration: 'enabled' })),
    // The pages are written by the build; the browser takes them over instead of drawing them again.
    provideClientHydration(),
    { provide: TitleStrategy, useClass: PageHeadStrategy },
  ],
};
