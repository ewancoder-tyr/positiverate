import { InjectionToken } from '@angular/core';

/** What the host app gives the constructor. Everything else comes from the constructor's API. */
export interface AuthoringHost {
  /** Such as `/api/authoring`. */
  readonly api: string;
  /** The engine's description of what a course can hold, such as `/api/engine`. The forms are made from it. */
  readonly engine: string;
  /** The host's page a pilot comes from and goes back to. */
  readonly back: { readonly label: string; readonly link: string };
  /** Called once a course has been put in the host's school to be tried. */
  openCourse(courseId: string): void | Promise<void>;
}

export const AUTHORING_HOST = new InjectionToken<AuthoringHost>('AUTHORING_HOST');
