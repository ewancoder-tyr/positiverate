import { Location } from '@angular/common';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { ApiService } from './api.service';
import { CatalogCourse, CatalogResponse } from './api/contracts';
import { CoursesService, keptVoice } from './courses.service';

/** Decimal megabytes, as download sizes are quoted. */
const MB = 1_000_000;

export function downloadSize(bytes: number): string {
  return bytes < MB ? 'under 1 MB' : `${Math.round(bytes / MB)} MB`;
}

/**
 * The course catalog and downloading from it. It is read through the school, never from the catalog itself,
 * and again whenever the installed courses change.
 */
@Injectable({ providedIn: 'root' })
export class CatalogService {
  private readonly api = inject(ApiService);
  private readonly courses = inject(CoursesService);
  private readonly location = inject(Location);

  /** Null until the school answers, and when it does not. */
  readonly catalog = signal<CatalogResponse | null>(null);
  readonly reading = signal(false);
  /** The id of the course being downloaded. */
  readonly downloading = signal<string | null>(null);
  /** Why the last download was refused, on the course it was for. */
  readonly problem = signal<{ id: string; text: string } | null>(null);
  /** The sentence shown once a download is installed. */
  readonly done = signal<string | null>(null);

  /** Empty when the catalog could not be read. */
  readonly offered = computed<CatalogCourse[]>(() => (this.catalog()?.state === 'ok' ? this.catalog()!.courses : []));

  constructor() {
    // What the school has of each course changes with the installed courses. The school caches the catalog, so this does not reach the catalog itself.
    effect(() => {
      this.courses.all();
      untracked(() => void this.read(false));
    });
  }

  entry(courseId: string): CatalogCourse | undefined {
    return this.offered().find((c) => c.id === courseId);
  }

  /** fresh has the school ask the catalog itself again. */
  async read(fresh: boolean): Promise<void> {
    this.reading.set(true);
    try {
      this.catalog.set(await (fresh ? this.api.refreshCatalog() : this.api.catalog()));
    } catch {
      // The school did not answer: the catalog stays as it was.
    } finally {
      this.reading.set(false);
    }
  }

  /**
   * Asks first when the download replaces the installed version.
   * @param thenHome Lands on the course's Home afterwards: a first course reloads the app, and this sets where.
   */
  async download(course: CatalogCourse, thenHome = false): Promise<void> {
    if (course.state === 'update' && !window.confirm(
      `Update ${course.title} from version ${course.installedVersion} to version ${course.version}?\n\n`
      + 'The voice you added is kept. The version you have now is not deleted: it is moved into the .removed folder beside it.\n\n'
      + 'Your recordings, logbook time, progress, and grades are kept.')) return;

    this.downloading.set(course.id);
    this.problem.set(null);
    this.done.set(null);
    const here = this.location.path();
    try {
      if (thenHome) this.location.replaceState('/');
      const result = await this.courses.download(course.id);
      this.done.set(`${result.course.title}, version ${result.course.version},${keptVoice(result.voiceKept)}`);
    } catch (e) {
      if (thenHome) this.location.replaceState(here);
      this.problem.set({ id: course.id, text: (e as Error).message });
    } finally {
      this.downloading.set(null);
    }
  }
}
