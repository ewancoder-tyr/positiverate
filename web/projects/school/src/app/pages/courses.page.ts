import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../api.service';
import { CourseSummary, MasteryStanding } from '../api/contracts';
import { CatalogService } from '../catalog.service';
import { CourseCatalog } from '../components/course-catalog';
import { CourseCatalogState } from '../components/course-catalog-state';
import { arrange, COURSE_SORTS } from '../course-arrange';
import { ListState } from '../list-state.service';
import { CourseVoices } from '../components/course-voices';
import { ControlService } from '../control.service';
import { SHOW_CONSTRUCTOR } from '../features';
import { CoursesService, keptVoice } from '../courses.service';
import { PlaneGlyph } from 'ui';
import { ProgressService } from '../progress.service';
import { WipMark } from '../components/wip-mark';
import { CourseSeal } from '../components/course-seal';
import { MasteryLadder } from '../components/mastery-ladder';
import { masteryTitle } from '../mastery';

/** One copy of a course that is in both course folders. */
interface Copy {
  place: string;
  version: number;
  taught: boolean;
}

/**
 * Your courses on top, then the catalog's courses you don't have (CourseCatalog), both searched and sorted by one bar.
 * Every course is treated the same, the one the school came with included.
 * Making a course, installing one from a file, and the folders are under Advanced, so they don't read as more courses.
 */
@Component({
  selector: 'app-courses',
  styleUrl: './courses.page.scss',
  imports: [RouterLink, DatePipe, PlaneGlyph, CourseCatalog, CourseCatalogState, WipMark, CourseVoices, CourseSeal, MasteryLadder],
  template: `
    <header class="page-head">
      <h1>Courses</h1>
      @if (courses.all().length) {
        <p class="lede">The school shows one course at a time: the one you are taking. Your progress in the others is kept.</p>
      } @else {
        <p class="lede">The school has no course yet. Download one to begin: it needs the internet this once.</p>
      }
    </header>

    @if (findable()) {
      <div class="find" role="search">
        <input type="search" class="search" placeholder="Search by name" aria-label="Search courses by name" [value]="lists.coursesQuery()" (input)="lists.coursesQuery.set(search.value)" #search />
        <label class="sort small muted">Sort
          <select [value]="lists.coursesSort()" (change)="lists.coursesSort.set($any(order.value))" #order>
            @for (s of sorts; track s.value) { <option [value]="s.value">{{ s.label }}</option> }
          </select>
        </label>
      </div>
    }

    @if (courses.all().length) {
      <section class="mine">
      <h2>Your courses</h2>
      @if (!mine().length) { <p class="muted">None of your courses is called “{{ lists.coursesQuery() }}”.</p> }
      <ul class="course-list">
        @for (c of mine(); track c.manifest.id) {
          @let active = c.manifest.id === courses.active()?.manifest?.id;
          <li class="course" [class.active]="active" [class.unfinished]="c.manifest.unfinished">
            <div class="course-head">
              <h3>{{ c.manifest.title }}@if (c.manifest.unfinished) { <app-wip-mark /> }</h3>
              @if (active) { <span class="taking eyebrow">Taking now</span> }
            </div>
            <p class="muted small">
              {{ c.manifest.aircraft }} · @if (c.manifest.author) { by {{ c.manifest.author }} · } version {{ c.manifest.version }}
              @if (twoFolders()) { · in the {{ folderName(c.place) }} }
            </p>
            <app-course-catalog-state [course]="c.manifest.id" />
            <p>{{ c.manifest.summary }}</p>
            @if (c.completedAt) {
              @let m = shownMastery(c);
              <a class="completed" [routerLink]="['/courses', c.manifest.id, 'certificate']">
                <app-course-seal class="seal" [stars]="m?.level ?? null" [captain]="!!m?.captain" />
                <span class="said">
                  <b>Course complete</b> <span class="muted small">{{ c.completedAt | date: 'd MMM y' }}</span>
                  @if (m) {
                    <span class="level"><app-mastery-ladder [standing]="m" compact /> <span class="small" [class.captain]="m.captain">{{ titleOf(m) }}</span></span>
                  }
                </span>
                <span class="open small">Certificate →</span>
              </a>
            } @else {
            <div class="course-progress">
              <div class="bar" role="progressbar" [attr.aria-valuenow]="c.done" aria-valuemin="0" [attr.aria-valuemax]="c.lessons"><i [style.width.%]="c.lessons ? (c.done / c.lessons) * 100 : 0"></i></div>
              <span class="mono small">{{ c.done }}/{{ c.lessons }} lessons · {{ c.stages }} {{ c.stages === 1 ? 'stage' : 'stages' }}</span>
            </div>
            }
            @if (c.duplicate) {
              <div class="duplicate" role="alert">
                <p><b>This course is installed twice,</b> once in each course folder. The higher version is used. Remove the copy you do not want.</p>
                <ul>
                  @for (copy of copies(c); track copy.place) {
                    <li>
                      <span><b>{{ copy.taught ? 'Taught' : 'Not used' }}:</b> version {{ copy.version }} in the {{ folderName(copy.place) }}</span>
                      <span class="mono small path">{{ pathOf(copy.place, c.manifest.id) }}</span>
                      <button type="button" class="remove" [disabled]="control.readOnly() || busy()" (click)="remove(c.manifest.id, c.manifest.title + ', version ' + copy.version, copy.place)">Remove this copy</button>
                    </li>
                  }
                </ul>
              </div>
            }
            <app-course-voices [course]="c.manifest.id" />
            <div class="course-actions">
              @if (active) {
                <a class="primary" routerLink="/plan">{{ c.done ? 'Continue' : 'Open the flight plan' }} <app-plane-glyph /></a>
              } @else {
                <button type="button" class="ghost" [disabled]="control.readOnly() || busy()" (click)="take(c.manifest.id)">Take this course</button>
              }
              <span class="quiet-actions">
                <a class="quiet" [routerLink]="['/courses', c.manifest.id, 'voice']" title="Give the instructor’s lines in this course a voice of the course’s own: your recordings, or Piper’s.">Add voice</a>
                @if (canMake) {
                  <a class="quiet" routerLink="/authoring" [queryParams]="{ from: c.manifest.id }" title="Starts a course of your own from a copy of this one, under a new id.">Duplicate</a>
                }
                <a class="quiet" [href]="api.courseArchiveUrl(c.manifest.id)" download title="Saves the course as one file, to keep or to give to someone: they add it with Add a course.">Export</a>
                @if (!c.duplicate) {
                  <button type="button" class="remove" [disabled]="control.readOnly() || busy()" (click)="remove(c.manifest.id, c.manifest.title, c.place, !!c.covered)">Remove</button>
                }
              </span>
            </div>
          </li>
        }
      </ul>
      </section>
    }
    @if (problem(); as p) { <p class="problem" role="alert">{{ p }}</p> }

    <app-course-catalog [starting]="!courses.all().length" [query]="lists.coursesQuery()" [sort]="lists.coursesSort()" />

    @if (courses.refused().length) {
      <section class="panel refused">
        <h2>Could not be read</h2>
        <p class="muted small">These course folders have a mistake in them, so the school runs without them.</p>
        <ul>
          @for (r of courses.refused(); track r.place + '/' + r.folder) {
            <li>
              <b class="mono">{{ r.folder }}</b>
              @if (twoFolders()) { <span class="muted small">in the {{ folderName(r.place) }}</span> }
              <span class="small">{{ r.problem }}</span>
              <button type="button" class="remove" [disabled]="control.readOnly() || busy()" (click)="remove(r.folder, r.folder, r.place)">Remove</button>
            </li>
          }
        </ul>
      </section>
    }

    <details class="advanced">
      <summary>Advanced</summary>
    @if (canMake) {
      <section class="make">
        <h3>Make a course</h3>
        <p class="muted small">Start a new course, or change a copy of one you have, and try it in the school.</p>
        <a class="ghost" routerLink="/authoring">Make a course</a>
      </section>
    }

    <section class="install">
      <h3>Add a course from a file</h3>
      <p class="muted small">A course comes as one zip file, such as Export makes. The school checks it first, and asks before it replaces a course you have.</p>
      <input #file type="file" accept=".zip,application/zip" hidden (change)="install(file)" />
      <button type="button" class="ghost" [disabled]="control.readOnly() || busy()" (click)="file.click()">{{ installing() ? 'Checking the course…' : 'Install a course from a file' }}</button>
      @if (installProblem(); as p) { <p class="problem" role="alert">{{ p }}</p> }
      @if (installed(); as title) { <p class="small" role="status">{{ title }}</p> }
    </section>

    @if (courses.hidden().length) {
      <section class="hidden-courses">
        <h3>Removed</h3>
        <p class="muted small">These courses came in a read-only folder, so removing one only hides it.</p>
        <ul>
          @for (h of courses.hidden(); track h.id) {
            <li>
              <b>{{ h.title ?? h.id }}</b>
              @if (h.version) { <span class="muted small">version {{ h.version }}</span> }
              <button type="button" class="ghost" [disabled]="control.readOnly() || busy()" (click)="show(h.id)">Show again</button>
            </li>
          }
        </ul>
      </section>
    }

    @if (courses.folders().length) {
      <section class="folders">
        <h3>Where courses are kept</h3>
        <p class="muted small">Every course is one folder. You can also copy or unzip a course’s folder into a courses folder by hand. A course you remove or replace is kept for a while in the <span class="mono">.removed</span> folder inside its courses folder: move it back out and look for courses again to have it back.</p>
        @if (readOnlyMain()) {
          <p class="muted small">The main folder is read-only. A course you add, update, or give a voice goes into the additional folder, where it takes the place of the one in the main folder.</p>
        }
        <dl>
          @for (f of courses.folders(); track f.place) {
            <dt>{{ f.place === 'main' ? 'Main folder' : 'Additional folder' }}</dt>
            <dd>
              <span class="mono small path">{{ f.path }}</span>
              @if (!f.exists) { <span class="problem small">Not found. It is made when a course is added.</span> }
              @if (f.takesNew && twoFolders()) { <span class="muted small">A course you add goes here.</span> }
              @if (!f.writable) { <span class="muted small">Read-only.</span> }
            </dd>
          }
          @if (!twoFolders() && !readOnlyMain()) {
            <dt>Additional folder</dt>
            <dd class="muted small">None. To keep courses in a second folder as well, on another drive for instance, set <span class="mono">Courses:ExtraDir</span> in <span class="mono">appsettings.json</span> beside the program and start the school again.</dd>
          }
        </dl>
        <button type="button" class="remove" [disabled]="control.readOnly() || busy()" (click)="rescan()">Look for courses again</button>
      </section>
    }
    </details>
  `,
})
export class CoursesPage {
  protected readonly canMake = SHOW_CONSTRUCTOR;
  protected readonly courses = inject(CoursesService);
  protected readonly control = inject(ControlService);
  protected readonly api = inject(ApiService);
  private readonly progress = inject(ProgressService);
  private readonly shop = inject(CatalogService);
  protected readonly lists = inject(ListState);
  protected readonly sorts = COURSE_SORTS;

  /** By a date, a course takes the catalog's, and one not in the catalog comes last. */
  protected readonly mine = computed(() => arrange(this.courses.all(), this.lists.coursesQuery(), this.lists.coursesSort(), (c) => {
    const entry = this.shop.entry(c.manifest.id);
    return { title: c.manifest.title, updatedAt: entry?.updatedAt, addedAt: entry?.addedAt };
  }));

  /** Search and sort are offered once there is more than one course, yours and the catalog's together. */
  protected readonly findable = computed(() => {
    const yours = new Set(this.courses.all().map((c) => c.manifest.id));
    return yours.size + this.shop.offered().filter((c) => !yours.has(c.id)).length > 1;
  });
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);
  /** With one courses folder, no course says where it is. */
  protected readonly twoFolders = computed(() => this.courses.folders().length > 1);
  /** The main folder came with the program and can't be written, as in the AppImage. */
  protected readonly readOnlyMain = computed(() => this.courses.folders().some((f) => f.place === 'main' && !f.writable));

  constructor() {
    // The progress shown is as fresh as the visit.
    this.courses.refresh().catch(() => undefined);
  }

  protected readonly installing = signal(false);
  protected readonly installProblem = signal<string | null>(null);
  /** The sentence saying what was just installed. */
  protected readonly installed = signal<string | null>(null);

  /** A completed course's mastery, unless the student sees only passed or not passed, or a lesson in it was ticked without a pass. */
  protected shownMastery(course: CourseSummary): MasteryStanding | null {
    const m = course.mastery;
    return m && m.level >= 1 && !this.progress.hideMastery() ? m : null;
  }

  protected readonly titleOf = masteryTitle;

  protected folderName(place: string): string {
    return place === 'main' ? 'main folder' : 'additional folder';
  }

  protected pathOf(place: string, courseId: string): string {
    const folder = this.courses.folders().find((f) => f.place === place)?.path ?? '';
    return `${folder}${folder.includes('\\') ? '\\' : '/'}${courseId}`;
  }

  /** The taught copy first. */
  protected copies(course: CourseSummary): Copy[] {
    return [
      { place: course.place, version: course.manifest.version, taught: true },
      { place: course.duplicate!.place, version: course.duplicate!.version, taught: false },
    ];
  }

  /** A course that is already installed is replaced only after the student confirms. */
  protected async install(input: HTMLInputElement): Promise<void> {
    const archive = input.files?.[0];
    // The same file can be chosen again after a refusal.
    input.value = '';
    if (!archive) return;

    this.busy.set(true);
    this.installing.set(true);
    this.installProblem.set(null);
    this.installed.set(null);
    try {
      let result = await this.courses.install(archive);
      if (!result.installed) {
        if (!window.confirm(this.replaceQuestion(result.course.id, result.course.version, result.existing?.title, result.existing?.version))) return;
        result = await this.courses.install(archive, true);
      }
      this.installed.set(`${result.course.title}, version ${result.course.version},${keptVoice(result.voiceKept)}`);
    } catch (e) {
      this.installProblem.set((e as Error).message);
    } finally {
      this.busy.set(false);
      this.installing.set(false);
    }
  }

  private replaceQuestion(courseId: string, version: number, title?: string, installed?: number): string {
    const there = installed === undefined
      ? `A folder named ${courseId} is already among the courses, and the school could not read it.`
      : `${title} version ${installed} is installed.`;
    const caution = installed === undefined || version > installed ? ''
      : version === installed ? '\n\nThis file is the same version as the one installed.'
      : '\n\nThis file is an older version than the one installed.';
    return `${there} Replace it with version ${version}?${caution}\n\nThe voice you added is kept. The version you have now is not deleted: it is moved into the .removed folder beside it. Your recordings, logbook time, and progress are kept.`;
  }

  /** A course in a read-only folder is hidden instead, and so is the one that a course in the other folder covers. */
  protected async remove(courseId: string, title: string, place: string, covered = false): Promise<void> {
    const writable = this.courses.folders().find((f) => f.place === place)?.writable ?? true;
    const where = !writable
      ? 'It is in a read-only folder, so it is only hidden. You can show it again from this page.'
      : `Its folder is not deleted: it is moved into the .removed folder beside it.\n${this.pathOf(place, courseId)}` +
        (covered ? '\n\nThe version in the read-only folder is hidden too.' : '');
    if (!window.confirm(`Remove ${title}?\n\n${where}\n\nYour recordings, logbook time, and progress in it are kept, and come back if you add the course again.`)) return;

    await this.change(() => this.courses.remove(courseId, place));
  }

  protected show(courseId: string): Promise<void> {
    return this.change(() => this.courses.show(courseId));
  }

  protected rescan(): Promise<void> {
    return this.change(() => this.courses.rescan());
  }

  private async change(change: () => Promise<void>): Promise<void> {
    this.busy.set(true);
    this.problem.set(null);
    this.installed.set(null);
    this.installProblem.set(null);
    try {
      await change();
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }

  protected async take(courseId: string): Promise<void> {
    this.busy.set(true);
    this.problem.set(null);
    try {
      await this.progress.chooseCourse(courseId);
    } catch (e) {
      this.problem.set((e as Error).message);
      this.busy.set(false);
    }
  }
}
