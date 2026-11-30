import { Component, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ReadMore } from '../api.service';
import { TheoryTopic } from '../api/contracts';
import { SyllabusService } from '../syllabus.service';
import { SHOW_THEORY } from '../features';

@Component({
  selector: 'app-lesson-topics',
  imports: [RouterLink],
  template: `
    <section>
      <h2>{{ reference() ? 'The wider topic' : 'What to know' }}</h2>
      @if (reference()) { <p class="muted small">For reference. The lesson needs only what is above.</p> }
      @for (t of topics(); track t.id; let first = $first) {
        <details class="topic" [open]="first && !reference()">
          <summary><b>{{ t.title }}</b> <span class="muted small">{{ t.tagline }}</span></summary>
          @if (t.figure; as f) {
            <figure class="theory-figure">
              <img [src]="syllabus.picture(f.src)" [alt]="f.alt" width="1200" loading="lazy" />
              <figcaption>
                {{ f.caption }}
                @if (f.key) {
                  <ul class="figure-key">@for (k of f.key; track k.label) { <li><i [class]="k.color"></i>{{ k.label }}</li> }</ul>
                }
              </figcaption>
            </figure>
          }
          <ul class="theory">
            @for (p of t.points; track p.text) {
              <li>{{ p.text }}@if (p.sub) { <ul>@for (x of p.sub; track x) { <li>{{ x }}</li> }</ul> }</li>
            }
          </ul>
          @if (showTheory) { <p class="small"><a class="inline" [routerLink]="['/theory', t.id]">{{ t.points.length ? 'Open the full topic, with background' : 'Open the topic' }} →</a></p> }
        </details>
      }
      @if (readMore(); as links) {
        <h3>Further reading</h3>
        <div class="links-row">
          @for (r of links; track r.label) {
            <a [href]="r.url" target="_blank" rel="noopener">{{ r.label }} ↗</a>
          }
        </div>
      }
    </section>
  `,
  styleUrl: './lesson-topics.scss',
})
export class LessonTopics {
  protected readonly showTheory = SHOW_THEORY;
  protected readonly syllabus = inject(SyllabusService);
  readonly topics = input.required<TheoryTopic[]>();
  readonly readMore = input<ReadMore[]>();
  /** The lesson has its own short theory, so the topics are only for reference and stay folded. */
  readonly reference = input(false);
}
