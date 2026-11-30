import { Component, computed, inject, input } from '@angular/core';
import { PlaneGlyph } from 'ui';
import { CatalogCourse } from '../api/contracts';
import { CatalogService, downloadSize } from '../catalog.service';
import { arrange, CourseSort } from '../course-arrange';
import { ControlService } from '../control.service';
import { WipMark } from './wip-mark';

/** Official courses, or community ones, which are shown apart under their own heading. */
interface Shelf {
  community: boolean;
  courses: CatalogCourse[];
}

/**
 * The catalog's courses the school does not have yet. An installed course is not listed: its card says what the catalog has of it (`course-catalog-state`).
 * A school without a catalog shows nothing, and one whose catalog can't be reached shows one quiet line.
 * In a school with no course yet, the first finished official course stands on top as the place to start; the catalog's order decides which.
 */
@Component({
  selector: 'app-course-catalog',
  styleUrl: './course-catalog.scss',
  imports: [WipMark, PlaneGlyph],
  template: `
    @if (shop.catalog(); as c) {
      @if (c.state === 'unavailable') {
        <p class="unavailable muted small" role="status">
          The course catalog can’t be read right now. {{ c.problem }} Your courses work as usual.
          <button type="button" class="again" [disabled]="shop.reading()" (click)="shop.read(true)">Check again</button>
        </p>
      } @else if (c.state === 'ok') {
        @if (first(); as f) {
          <section class="start">
            <span class="eyebrow">Start here</span>
            <h2>{{ f.title }}</h2>
            <p>{{ f.summary }}</p>
            <p class="muted small">{{ f.aircraftName ?? f.aircraft }} · {{ f.stages }} {{ f.stages === 1 ? 'stage' : 'stages' }}, {{ f.lessons }} {{ f.lessons === 1 ? 'lesson' : 'lessons' }}</p>
            <div class="get">
              <button type="button" class="primary" [disabled]="control.readOnly() || !!shop.downloading()" (click)="shop.download(f, true)">
                {{ shop.downloading() === f.id ? 'Downloading…' : 'Download and start' }} <app-plane-glyph />
              </button>
              <span class="size">{{ size(f) }}</span>
            </div>
            @if (shop.problem()?.id === f.id) { <p class="problem" role="alert">{{ shop.problem()!.text }}</p> }
          </section>
        }
        <section class="catalog">
          <div class="catalog-head">
            <h2>{{ starting() ? 'Course catalog' : 'More courses to download' }}</h2>
            <button type="button" class="again" [disabled]="shop.reading() || !!shop.downloading()" (click)="shop.read(true)">Check again</button>
          </div>
          <p class="muted small">From {{ c.host }}.</p>
          @if (!notHere().length) {
            <p class="muted">{{ c.courses.length ? 'You have every course of the catalog.' : 'The catalog has no course yet.' }}</p>
          } @else if (!shelves().length) {
            <p class="muted">No course to download is called “{{ query() }}”.</p>
          }
          @for (shelf of shelves(); track shelf.community) {
            @if (shelf.community) {
              <h3 class="community">Community courses</h3>
              <p class="muted small">Made by other pilots, not by this school. I have not checked what they teach.</p>
            }
            <ul class="offers">
              @for (o of shelf.courses; track o.id) {
                <li class="offer" [class.unfinished]="o.unfinished">
                  <div class="offer-head">
                    <h3>{{ o.title }}@if (o.unfinished) { <app-wip-mark /> }</h3>
                    @if (o.official) { <span class="eyebrow official">Official</span> }
                  </div>
                  <p class="muted small">
                    {{ o.aircraftName ?? o.aircraft }} · by {{ o.author }} · version {{ o.version }} ·
                    {{ o.stages }} {{ o.stages === 1 ? 'stage' : 'stages' }}, {{ o.lessons }} {{ o.lessons === 1 ? 'lesson' : 'lessons' }}
                  </p>
                  <p>{{ o.summary }}</p>
                  <div class="get">
                    @if (o.state === 'newerSchool') {
                      <span class="state muted small">Needs a newer school</span>
                    } @else {
                      <button type="button" class="ghost" [disabled]="control.readOnly() || !!shop.downloading()" (click)="shop.download(o)">{{ shop.downloading() === o.id ? 'Downloading…' : 'Download' }}</button>
                      <span class="size">{{ size(o) }}</span>
                      @if (o.laterVersion) { <span class="muted small">Version {{ o.laterVersion }} needs a newer school.</span> }
                    }
                  </div>
                  @if (shop.problem()?.id === o.id) { <p class="problem" role="alert">{{ shop.problem()!.text }}</p> }
                </li>
              }
            </ul>
          }
          @if (shop.done(); as title) { <p class="small" role="status">{{ title }}</p> }
        </section>
      }
    }
  `,
})
export class CourseCatalog {
  protected readonly shop = inject(CatalogService);
  protected readonly control = inject(ControlService);

  /** Whether the school has no course yet: the catalog then says where to start. */
  readonly starting = input(false);
  /** Searched for in a course's name. */
  readonly query = input('');
  readonly sort = input<CourseSort>('default');

  /** The catalog's courses the school does not have. */
  protected readonly notHere = computed(() => this.shop.offered().filter((c) => c.state === 'available' || c.state === 'newerSchool'));

  /** The course to start with in a school that has none: the first finished official one, in the catalog's order. */
  protected readonly first = computed<CatalogCourse | null>(() =>
    this.starting() ? this.notHere().find((c) => c.official && !c.unfinished && c.state === 'available') ?? null : null);

  /** Official first, then community. A kind with no course is left out. */
  protected readonly shelves = computed<Shelf[]>(() => {
    const listed = arrange(this.notHere().filter((c) => c.id !== this.first()?.id), this.query(), this.sort(), (c) => c);
    return [false, true].map((community) => ({ community, courses: listed.filter((c) => c.official !== community) })).filter((shelf) => shelf.courses.length);
  });

  protected size(course: CatalogCourse): string {
    return downloadSize(course.size);
  }
}
