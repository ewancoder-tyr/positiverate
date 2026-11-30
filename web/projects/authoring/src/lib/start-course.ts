import { Component, computed, effect, input, output, signal } from '@angular/core';
import { StartDraftRequest, StartingCourse } from './contracts';
import { idFromTitle, isCourseId } from './course-id';

type Way = 'new' | 'copy' | 'change';

/**
 * New from the template, a copy of an installed course under a new id, or an installed course as it is.
 * It only asks: the page starts the course.
 */
@Component({
  selector: 'app-start-course',
  styleUrl: './start-course.scss',
  template: `
    <div class="ways" role="radiogroup" aria-label="How to start">
      <button type="button" role="radio" [attr.aria-checked]="way() === 'new'" [class.on]="way() === 'new'" (click)="way.set('new')">A new course</button>
      <button type="button" role="radio" [attr.aria-checked]="way() === 'copy'" [class.on]="way() === 'copy'" [disabled]="!courses().length" (click)="way.set('copy')">A copy of a course</button>
      <button type="button" role="radio" [attr.aria-checked]="way() === 'change'" [class.on]="way() === 'change'" [disabled]="!courses().length" (click)="way.set('change')">Change a course</button>
    </div>

    <p class="muted small">
      @switch (way()) {
        @case ('new') { One stage with a lesson to read and a lesson to fly, ready to be changed into yours. }
        @case ('copy') { Everything the course has, its voice included, under an id and a title of your own. Changed numbers do not make a course for another aircraft: check every figure and procedure against that aircraft’s POH, and fly it. }
        @case ('change') { The course keeps its id. When you try it, it takes the place of the one in the school, which is kept aside. }
      }
    </p>

    @if (way() !== 'new') {
      <label>
        <span class="eyebrow">Course</span>
        <select (change)="source.set($any($event.target).value)">
          @for (c of courses(); track c.id) { <option [value]="c.id" [selected]="c.id === source()">{{ c.title }}</option> }
        </select>
      </label>
    }
    @if (way() !== 'change') {
      <label>
        <span class="eyebrow">Title</span>
        <input type="text" maxlength="120" [value]="title()" (input)="title.set($any($event.target).value)" />
      </label>
      <label>
        <span class="eyebrow">Author</span>
        <input type="text" maxlength="120" autocomplete="name" [value]="author()" (input)="author.set($any($event.target).value)" />
        @if (way() === 'copy') { <span class="muted small">Your name, not the name on the course you copy.</span> }
      </label>
      <label>
        <span class="eyebrow">Id</span>
        <input type="text" class="mono" maxlength="64" spellcheck="false" [value]="id()" (input)="typedId.set($any($event.target).value)" />
        <span class="muted small">Lower-case letters, digits, and hyphens. It names the course’s folder and cannot be changed later.</span>
      </label>
    }

    <button type="button" class="primary" [disabled]="disabled() || !request()" (click)="start.emit(request()!)">Start</button>
  `,
})
export class StartCourse {
  readonly courses = input.required<StartingCourse[]>();
  /** The id of the course to offer a copy of. */
  readonly from = input<string>();
  readonly disabled = input(false);
  readonly start = output<StartDraftRequest>();

  protected readonly way = signal<Way>('new');
  protected readonly source = signal('');
  protected readonly title = signal('');
  protected readonly author = signal('');
  /** Until an id is typed, it follows the title. */
  protected readonly typedId = signal<string | null>(null);
  protected readonly id = computed(() => this.typedId() ?? idFromTitle(this.title()));

  /** Null while something is missing. */
  protected readonly request = computed<StartDraftRequest | null>(() => {
    const from = this.way() === 'new' ? undefined : this.source() || undefined;
    if (this.way() === 'change') return from ? { from } : null;
    if (this.way() === 'copy' && !from) return null;
    return isCourseId(this.id()) ? { from, id: this.id(), title: this.title().trim() || undefined, author: this.author().trim() || undefined } : null;
  });

  constructor() {
    effect(() => {
      const courses = this.courses();
      const asked = courses.find((c) => c.id === this.from());
      if (asked) this.way.set('copy');
      this.source.set(asked?.id ?? courses[0]?.id ?? '');
    });
  }
}
