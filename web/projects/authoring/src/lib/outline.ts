import { Component, computed, input, output, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AddLessonRequest, LessonSummary } from './contracts';
import { idFromTitle, isCourseId } from './course-id';
import { LessonPlace, addSection, addStage, dropLesson, kindOf, lessonsOf, moveLesson, moveSection, moveStage, placeLesson, removeSection, removeStage, sectionsOf, setSection, setStage, stagesOf, unplaced } from './course-outline';
import { Json, JsonObject } from './shape-values';

const KINDS = [
  { kind: 'flown', word: 'Flown lesson', about: 'Flown in the sim and graded: tasks, steps, and checks.' },
  { kind: 'ground', word: 'Ground lesson', about: 'Read and ticked by hand: a procedure, a briefing.' },
  { kind: 'study', word: 'Study lesson', about: 'Sends the pilot to material elsewhere: a chapter, a video.' },
  { kind: 'drill', word: 'Questions', about: 'Questions answered from memory, with their answers.' },
  { kind: 'milestone', word: 'Milestone', about: 'Ends a stage: what the pilot can do now, and the stage’s exam.' },
] as const;

/**
 * Everything is changed in place. It holds only what is being typed for a new lesson: each change goes out as the whole
 * changed outline, and adding or deleting a lesson is asked of the page.
 */
@Component({
  selector: 'app-course-outline',
  styleUrl: './outline.scss',
  imports: [RouterLink],
  template: `
    @for (stage of stages(); track $index; let s = $index) {
      <section class="stage">
        <header>
          <span class="number">Stage {{ s + 1 }}</span>
          <input type="text" class="title" aria-label="Stage title" maxlength="120" [value]="text(stage['title'])" (change)="changed.emit(setStage(course(), s, { title: $any($event.target).value }))" />
          <span class="acts">
            <button type="button" class="act" [disabled]="$first" title="Move the stage up" aria-label="Move the stage up" (click)="changed.emit(moveStage(course(), s, -1))">↑</button>
            <button type="button" class="act" [disabled]="$last" title="Move the stage down" aria-label="Move the stage down" (click)="changed.emit(moveStage(course(), s, 1))">↓</button>
            <button type="button" class="act remove" [disabled]="count(stage) > 0" [attr.title]="count(stage) ? 'Move or delete its lessons first' : 'Delete the stage'" (click)="changed.emit(removeStage(course(), s))">Delete</button>
          </span>
        </header>
        <textarea class="summary" rows="1" aria-label="Stage summary" placeholder="What this stage teaches." [value]="text(stage['summary'])" (change)="changed.emit(setStage(course(), s, { summary: $any($event.target).value }))"></textarea>

        @for (section of sections(stage); track $index; let c = $index) {
          <div class="section">
            <header>
              <input type="text" class="title" aria-label="Section title" maxlength="120" [value]="text(section['title'])" (change)="changed.emit(setSection(course(), s, c, { title: $any($event.target).value }))" />
              <span class="acts">
                <button type="button" class="act" [disabled]="s === 0 && c === 0" title="Move the section up" aria-label="Move the section up" (click)="changed.emit(moveSection(course(), s, c, -1))">↑</button>
                <button type="button" class="act" [disabled]="$last && s === stages().length - 1" title="Move the section down" aria-label="Move the section down" (click)="changed.emit(moveSection(course(), s, c, 1))">↓</button>
                <button type="button" class="act remove" [disabled]="lessons(section).length > 0" [attr.title]="lessons(section).length ? 'Move or delete its lessons first' : 'Delete the section'" (click)="changed.emit(removeSection(course(), s, c))">Delete</button>
              </span>
            </header>
            <textarea class="summary" rows="1" aria-label="Section summary" placeholder="What these lessons have in common." [value]="text(section['summary'])" (change)="changed.emit(setSection(course(), s, c, { summary: $any($event.target).value }))"></textarea>

            <ol class="lessons">
              @for (id of lessons(section); track id; let l = $index) {
                <li>
                  <span class="kind" [class]="kind(id).tone">{{ kind(id).word }}</span>
                  @if (byId().get(id); as lesson) {
                    <a class="name" [routerLink]="['lesson', id]">{{ lesson.title }}</a>
                  } @else {
                    <span class="name muted">The course has no lesson called this</span>
                  }
                  <span class="mono small muted id">{{ id }}</span>
                  <span class="acts">
                    <button type="button" class="act" [disabled]="isFirst(s, c, l)" title="Move earlier" aria-label="Move the lesson earlier" (click)="changed.emit(moveLesson(course(), { stage: s, section: c, lesson: l }, -1))">↑</button>
                    <button type="button" class="act" [disabled]="isLast(s, c, l)" title="Move later" aria-label="Move the lesson later" (click)="changed.emit(moveLesson(course(), { stage: s, section: c, lesson: l }, 1))">↓</button>
                    <button type="button" class="act remove" title="Delete the lesson" [attr.aria-label]="'Delete the lesson ' + id" (click)="drop({ stage: s, section: c, lesson: l }, id)">Delete</button>
                  </span>
                </li>
              } @empty {
                <li class="none small">No lesson yet. A school takes the course once every section has one.</li>
              }
            </ol>

            @if (adding() === text(section['id'])) {
              <form class="new" (submit)="$event.preventDefault(); add(text(section['id']))">
                <div class="kinds" role="radiogroup" aria-label="What the lesson is">
                  @for (k of kinds; track k.kind) {
                    <button type="button" role="radio" [attr.aria-checked]="newKind() === k.kind" [class.on]="newKind() === k.kind" (click)="newKind.set(k.kind)">{{ k.word }}</button>
                  }
                </div>
                <p class="muted small">{{ about() }}</p>
                <div class="named">
                  <label><span class="eyebrow">Title</span><input type="text" maxlength="120" #title [value]="newTitle()" (input)="newTitle.set(title.value)" /></label>
                  <label><span class="eyebrow">Id</span><input type="text" class="mono" maxlength="64" spellcheck="false" #lessonId [value]="newId()" (input)="typedId.set(lessonId.value)" /></label>
                </div>
                @if (taken()) { <p class="problem small">The course already has a lesson called {{ newId() }}.</p> }
                <div class="adders">
                  <button type="submit" class="primary" [disabled]="disabled() || !ready()">Add the lesson</button>
                  <button type="button" class="ghost" (click)="adding.set(null)">Cancel</button>
                </div>
              </form>
            } @else {
              <button type="button" class="add" [disabled]="disabled()" (click)="begin(text(section['id']))">+ Add a lesson</button>
            }
          </div>
        }
        <button type="button" class="add" [disabled]="disabled()" (click)="changed.emit(addSection(course(), s))">+ Add a section</button>
      </section>
    } @empty {
      <p class="muted">The course has no stage yet.</p>
    }
    <button type="button" class="add stage-add" [disabled]="disabled()" (click)="changed.emit(addStage(course()))">+ Add a stage</button>

    @if (loose().length) {
      <section class="stage loose">
        <header><span class="number">Not in the syllabus</span></header>
        <p class="muted small">These lessons have a file and stand in no section. A school refuses the course until each is in a section or deleted.</p>
        <ol class="lessons">
          @for (lesson of loose(); track lesson.id) {
            <li>
              <span class="kind" [class]="kind(lesson.id).tone">{{ kind(lesson.id).word }}</span>
              <a class="name" [routerLink]="['lesson', lesson.id]">{{ lesson.title }}</a>
              <span class="mono small muted id">{{ lesson.id }}</span>
              <span class="acts">
                <select class="put" aria-label="Put in a section" (change)="place($any($event.target), lesson.id)">
                  <option value="">Put in…</option>
                  @for (stage of stages(); track $index; let s = $index) {
                    @for (section of sections(stage); track $index; let c = $index) { <option [value]="s + ' ' + c">Stage {{ s + 1 }} · {{ text(section['title']) }}</option> }
                  }
                </select>
                <button type="button" class="act remove" (click)="removeLesson.emit(lesson.id)">Delete</button>
              </span>
            </li>
          }
        </ol>
      </section>
    }
  `,
})
export class CourseOutline {
  /** As `course.json` holds it. */
  readonly course = input.required<Json | undefined>();
  /** Every lesson the course has a file of. */
  readonly all = input.required<readonly LessonSummary[]>();
  /** A change is being saved. */
  readonly disabled = input(false);
  readonly changed = output<JsonObject>();
  readonly addLesson = output<AddLessonRequest>();
  /** Deleted with its files. */
  readonly removeLesson = output<string>();

  protected readonly kinds = KINDS;
  protected readonly sections = sectionsOf;
  protected readonly lessons = lessonsOf;
  protected readonly setStage = setStage;
  protected readonly setSection = setSection;
  protected readonly moveStage = moveStage;
  protected readonly moveSection = moveSection;
  protected readonly moveLesson = moveLesson;
  protected readonly removeStage = removeStage;
  protected readonly removeSection = removeSection;
  protected readonly addStage = addStage;
  protected readonly addSection = addSection;

  protected readonly stages = computed(() => stagesOf(this.course()));
  protected readonly byId = computed(() => new Map(this.all().map((lesson) => [lesson.id, lesson])));
  protected readonly loose = computed(() => unplaced(this.course(), this.all()));
  /** The id of the section a lesson is being added to. */
  protected readonly adding = signal<string | null>(null);
  protected readonly newKind = signal<string>('flown');
  protected readonly newTitle = signal('');
  /** Until an id is typed, it follows the title. */
  protected readonly typedId = signal<string | null>(null);
  protected readonly newId = computed(() => this.typedId() ?? idFromTitle(this.newTitle()));
  protected readonly about = computed(() => KINDS.find((k) => k.kind === this.newKind())?.about ?? '');
  protected readonly taken = computed(() => this.byId().has(this.newId()));
  protected readonly ready = computed(() => !!this.newTitle().trim() && isCourseId(this.newId()) && !this.taken());

  protected text(value: Json | undefined): string {
    return typeof value === 'string' ? value : '';
  }

  protected count(stage: JsonObject): number {
    return sectionsOf(stage).reduce((sum, section) => sum + lessonsOf(section).length, 0);
  }

  protected kind(id: string) {
    return kindOf(this.byId().get(id));
  }

  protected isFirst(stage: number, section: number, lesson: number): boolean {
    return lesson === 0 && stage === 0 && section === 0;
  }

  protected isLast(stage: number, section: number, lesson: number): boolean {
    const sections = sectionsOf(this.stages()[stage]);
    return lesson === lessonsOf(sections[section]).length - 1 && stage === this.stages().length - 1 && section === sections.length - 1;
  }

  protected begin(section: string): void {
    this.adding.set(section);
    this.newTitle.set('');
    this.typedId.set(null);
  }

  protected add(section: string): void {
    if (!this.ready()) return;
    this.addLesson.emit({ id: this.newId(), title: this.newTitle().trim(), kind: this.newKind(), section });
    this.adding.set(null);
  }

  /** A lesson with a file is deleted with it, once the author agrees. One without a file is only taken out of its section. */
  protected drop(at: LessonPlace, id: string): void {
    const lesson = this.byId().get(id);
    if (!lesson) this.changed.emit(dropLesson(this.course(), at));
    else if (window.confirm(`Delete the lesson “${lesson.title}”${lesson.flown ? ' and its exercise' : ''}?\n\nUndo brings it back.`)) this.removeLesson.emit(id);
  }

  protected place(select: HTMLSelectElement, id: string): void {
    const [stage, section] = select.value.split(' ').map(Number);
    if (select.value) this.changed.emit(placeLesson(this.course(), stage, section, id));
    select.value = '';
  }
}
