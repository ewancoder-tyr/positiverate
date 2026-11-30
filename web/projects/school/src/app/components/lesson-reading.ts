import { Component, computed, inject, input } from '@angular/core';
import { LessonViewService } from '../lesson-view.service';
import { Exercise } from '../syllabus.service';
import { LessonBoard } from './lesson-board';
import { LessonInBrief } from './lesson-in-brief';
import { LessonTopics } from './lesson-topics';
import { PageBlocks } from './page-blocks';
import { SyllabusService } from '../syllabus.service';
import { StudyLesson } from './study-lesson';

const PRACTICE_NOTES: Record<string, string> = {
  effect: 'Now see it happen. Change one thing at a time and watch what the aircraft does.',
  maneuver: 'Now fly it to the standard.',
  ground: 'Now walk through it on the ground.',
  drill: 'Now answer aloud, then reveal each answer.',
  study: 'Now read it and watch it there, then come back.',
};

/** A lesson that is not flown for a grade (study, ground, knowledge check), with the kneeboard at its foot. The page gives the title above it. */
@Component({
  selector: 'app-lesson-reading',
  styleUrl: './lesson-reading.scss',
  imports: [PageBlocks, LessonInBrief, LessonTopics, StudyLesson, LessonBoard],
  template: `
    @let l = lesson();
    <article class="ex-main">
      @if (view.offered) {
        <label class="toggle view-toggle">
          <input type="checkbox" [checked]="full()" (change)="view.setShowTheory(!full())" />
          Show theory and background (WIP)
        </label>
      }

      @if (full()) {
        <div class="lesson-part">
          <span class="fix big mono">1</span>
          <div><h2>Theory</h2><p class="muted small">Read this first: just enough to know what you are about to see.</p></div>
        </div>
      }

      @if (full() && context(); as c) {
        <section>
          <h2>Why it matters</h2>
          <p>{{ c.text }}</p>
        </section>
      }

      @if (lessonTheory(); as brief) { <app-lesson-in-brief [brief]="brief" /> }

      @if (full() && theory().length) { <app-lesson-topics [topics]="theory()" [readMore]="context()?.readMore" [reference]="!!lessonTheory()" /> }

      @if (full()) {
        <div class="lesson-part">
          <span class="fix big mono">2</span>
          <div><h2>Practice</h2><p class="muted small">{{ practiceNote() }}</p></div>
        </div>
      }

      @if (full() || !lessonTheory() || l.incomplete) {
        <section>
          <h2>Briefing</h2>
          @if (full() || !lessonTheory()) { <p>{{ l.briefing }}</p> }
          @if (l.incomplete) {
            <p class="gap"><b>Note.</b> {{ l.incomplete }}</p>
          }
        </section>
      }

      @if (l.study; as st) { <app-study-lesson [study]="st" /> }

      @if (l.setup.length) {
        <section>
          <h2>Preflight setup</h2>
          <ul class="plain">
            @for (s of l.setup; track s) { <li>{{ s }}</li> }
          </ul>
        </section>
      }

      @if (l.trials) {
        <section>
          <h2>Demonstration</h2>
          <p class="muted">Change only this one thing, then watch what happens.</p>
          <div class="trials">
            @for (t of l.trials; track t.change) {
              <div class="trial">
                <div><span class="eyebrow">You change</span><p>{{ t.change }}</p></div>
                <div>
                  <span class="eyebrow see">You’ll see</span><p>{{ t.watch }}</p>
                  @if (t.tip) { <p class="muted small">{{ t.tip }}</p> }
                </div>
              </div>
            }
          </div>
        </section>
      }

      @for (sec of l.sections; track $index) {
        <section>
          <h2>{{ sec.title ?? 'Procedure' }}</h2>
          @if (sec.intro) { <p class="muted">{{ sec.intro }}</p> }
          <ol class="steps">
            @for (step of sec.steps; track step) { <li>{{ step }}</li> }
          </ol>
        </section>
      }

      @if (l.drill?.length) {
        <section>
          <h2>Questions</h2>
          <ol class="steps drill">
            @for (q of l.drill; track q.q) {
              <li><details><summary>{{ q.q }}</summary><p>{{ q.a }}</p></details></li>
            }
          </ol>
        </section>
      }

      @if (syllabus.block(l.diagram); as shown) { <app-page-blocks [blocks]="[shown]" [panels]="false" /> }

      @if (full() && l.commonMistakes?.length) {
        <section>
          <h2>Common mistakes</h2>
          <ol class="steps">@for (m of l.commonMistakes; track m) { <li>{{ m }}</li> }</ol>
        </section>
      }

      @if (full() && l.instructorNotes?.length) {
        <section>
          <h2>Instructor notes</h2>
          @for (n of l.instructorNotes; track n.text) {
            <div class="inote"><p>{{ n.text }}</p><p class="small muted">Source: {{ n.source }}</p></div>
          }
        </section>
      }
    </article>
    <app-lesson-board [lesson]="l" [next]="next()" />
  `,
})
export class LessonReading {
  readonly lesson = input.required<Exercise>();
  readonly next = input<Exercise>();

  protected readonly syllabus = inject(SyllabusService);
  protected readonly view = inject(LessonViewService);
  /** Whether the page shows everything, or only what the lesson needs. */
  protected readonly full = this.view.showTheory;
  protected readonly context = computed(() => this.lesson().context);
  protected readonly lessonTheory = computed(() => this.lesson().inBrief);
  protected readonly theory = computed(() => this.syllabus.topics(this.lesson().theory));
  protected readonly practiceNote = computed(() => PRACTICE_NOTES[this.lesson().kind] ?? '');
}
