import { RenderMode, ServerRoute } from '@angular/ssr';
import { NOT_FOUND, PAGES } from './pages';

// The build writes every page of the site and the missing page as static files. Any other address is drawn
// in the browser (index.csr.html), which the host only sends when the missing page was not built.
export const serverRoutes: ServerRoute[] = [
  ...PAGES.map((page) => ({ path: page.path, renderMode: RenderMode.Prerender as const })),
  { path: NOT_FOUND, renderMode: RenderMode.Prerender },
  { path: '**', renderMode: RenderMode.Client },
];
