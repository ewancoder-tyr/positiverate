import { Component, input } from '@angular/core';
import { LessonInBrief as Brief } from '../api.service';

/** A lesson's or part's own short theory: what you do, how it feels, and what is happening. */
@Component({
  selector: 'app-lesson-in-brief',
  template: `
    <section>
      <h2>{{ past() ? 'What you flew, and why it went that way' : 'This lesson' }}</h2>
      <dl class="lesson-theory">
        <div><dt>{{ past() ? 'What you did' : 'What you do' }}</dt><dd>{{ brief().do }}</dd></div>
        <div><dt>{{ past() ? 'How it should have felt' : 'How it feels' }}</dt><dd>{{ brief().feel }}</dd></div>
        <div><dt>{{ past() ? 'What was happening' : 'What is happening' }}</dt><dd>{{ brief().why }}</dd></div>
      </dl>
    </section>
  `,
  styleUrl: './lesson-in-brief.scss',
})
export class LessonInBrief {
  readonly brief = input.required<Brief>();
  /** Worded in the past tense, for the debrief. */
  readonly past = input(false, { transform: (value: boolean | string) => value !== false });
}
