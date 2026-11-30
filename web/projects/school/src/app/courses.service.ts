import { DOCUMENT } from '@angular/common';
import { Injectable, computed, inject, signal } from '@angular/core';
import { ApiService } from './api.service';
import { CourseInstallResult, CourseSummary, CoursesResponse } from './api/contracts';

/** The end of the "installed" sentence, with how much of the added voice survived the replacement. */
export function keptVoice(lines?: number): string {
  return !lines ? ' is installed.' : ` is installed. The voice you added was kept for ${lines} ${lines === 1 ? 'line' : 'lines'}.`;
}

const NONE: CoursesResponse = { courses: [], refused: [], folders: [], hidden: [] };

/**
 * The installed courses and the one the student is taking. Choosing another is saved on the server,
 * so every device follows, and reloads the app in that course.
 */
@Injectable({ providedIn: 'root' })
export class CoursesService {
  private readonly api = inject(ApiService);
  private readonly page = inject(DOCUMENT).defaultView;
  private readonly list = signal<CoursesResponse>(NONE);

  readonly all = computed(() => this.list().courses);
  /** Course folders the school could not read, each with the reason. */
  readonly refused = computed(() => this.list().refused);
  /** The main folder, and the additional one when it is set. */
  readonly folders = computed(() => this.list().folders);
  /** Courses of a read-only folder that the student removed. They can be shown again. */
  readonly hidden = computed(() => this.list().hidden);
  readonly active = computed<CourseSummary | undefined>(() => this.all().find((c) => c.manifest.id === this.list().active));

  /** Also sets which course every other request is about. */
  async load(): Promise<void> {
    try {
      this.list.set(await this.api.courses());
      this.api.courseId = this.list().active ?? null;
    } catch {
      // The server can't be reached: the pages say so.
    }
  }

  /** Does not change the course on show. */
  async refresh(): Promise<void> {
    this.list.set(await this.api.courses());
  }

  /** Without replace, an installed course of the same id is left alone, and the answer says what is there. */
  async install(archive: Blob, replace = false): Promise<CourseInstallResult> {
    const result = await this.api.installCourse(archive, replace);
    if (result.installed) await this.changed(result.course.id);
    return result;
  }

  /** Replaces an earlier version of the course. */
  async download(courseId: string): Promise<CourseInstallResult> {
    const result = await this.api.installFromCatalog(courseId);
    await this.changed(result.course.id);
    return result;
  }

  /** place says which copy when both course folders hold the course. */
  async remove(courseId: string, place?: string): Promise<void> {
    await this.api.removeCourse(courseId, place);
    await this.changed(courseId);
  }

  /** Shows again a course of a read-only folder that was removed. */
  async show(courseId: string): Promise<void> {
    await this.api.showCourse(courseId);
    await this.changed(courseId);
  }

  /** For a course added to or removed from the folders by hand. */
  async rescan(): Promise<void> {
    await this.api.rescanCourses();
    await this.refresh();
    if ((this.list().active ?? null) !== this.api.courseId) this.page?.location.reload();
  }

  /**
   * When the changed course is the one on show, or the active course is now another,
   * everything loaded is about the wrong course: the app is reloaded.
   */
  private async changed(courseId: string): Promise<void> {
    await this.refresh();
    if (courseId === this.api.courseId || (this.list().active ?? null) !== this.api.courseId) this.page?.location.reload();
  }
}
