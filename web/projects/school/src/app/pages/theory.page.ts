import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Crumbs } from '../components/crumbs';
import { ProgressService } from '../progress.service';
import { SyllabusService } from '../syllabus.service';

@Component({
  selector: 'app-theory-list',
  styleUrl: './theory.page.scss',
  imports: [RouterLink],
  template: `
    <header class="page-head">
      <h1>Theory</h1>
      <p class="lede">The reference, topic by topic. Each lesson shows the part it needs before you fly, so there is no need to read this first.</p>
    </header>
    <div class="theory-grid">
      @for (t of core; track t.id) {
        <a class="link-card" [routerLink]="['/theory', t.id]">
          <b>{{ t.title }}</b>
          <span class="muted small">{{ t.tagline }}</span>
          <span class="mono muted small">{{ t.count }} {{ t.count === 1 ? 'lesson' : 'lessons' }}</span>
        </a>
      }
    </div>
    <h2 class="theory-group">Ground school</h2>
    <p class="muted theory-group-note">The knowledge behind the later stages: weather, airports, radio, instruments, systems, and performance.</p>
    <div class="theory-grid">
      @for (t of additional; track t.id) {
        <a class="link-card" [routerLink]="['/theory', t.id]">
          <b>{{ t.title }}</b>
          <span class="muted small">{{ t.tagline }}</span>
          @if (t.count) {
            <span class="mono muted small">{{ t.count }} {{ t.count === 1 ? 'lesson' : 'lessons' }}</span>
          }
        </a>
      }
    </div>
  `,
})
export class TheoryListPage {
  protected readonly syllabus = inject(SyllabusService);
  private readonly topics = this.syllabus.theory.map((t) => ({
    ...t,
    count: this.syllabus.exercises.filter((e) => e.theory.includes(t.id)).length,
  }));
  protected readonly core = this.topics.filter((t) => !t.additional);
  protected readonly additional = this.topics.filter((t) => t.additional);
}

@Component({
  selector: 'app-theory-topic',
  styleUrl: './theory.page.scss',
  imports: [RouterLink, Crumbs],
  template: `
    @if (topic(); as t) {
      <app-crumbs [trail]="[{ label: 'Theory', link: '/theory' }, { label: t.title }]" />
      <header class="page-head">
        <h1>{{ t.title }}</h1>
        <p class="lede">{{ t.tagline }}</p>
      </header>
      <div class="ex-grid">
        <article class="ex-main">
          @if (t.figure; as f) {
            <figure class="theory-figure">
              <img [src]="syllabus.picture(f.src)" [alt]="f.alt" width="1200" loading="lazy" />
              <figcaption>
                {{ f.caption }}
                @if (f.key) {
                  <ul class="figure-key">
                    @for (k of f.key; track k.label) { <li><i [class]="k.color"></i>{{ k.label }}</li> }
                  </ul>
                }
              </figcaption>
            </figure>
          }
          @if (t.points.length) {
            <ul class="theory">
              @for (p of t.points; track p.text) {
                <li>
                  {{ p.text }}
                  @if (p.sub) {
                    <ul>@for (s of p.sub; track s) { <li>{{ s }}</li> }</ul>
                  }
                </li>
              }
            </ul>
          }
          @if (t.sections?.length) {
            <section class="theory-background">
              @if (t.points.length) { <h2 class="theory-group">Additional background</h2> }
              @for (sec of t.sections; track sec.title) {
                <h3>{{ sec.title }}</h3>
                <ul class="theory">
                  @for (p of sec.points; track p.text) {
                    <li>
                      {{ p.text }}
                      @if (p.sub) {
                        <ul>@for (s of p.sub; track s) { <li>{{ s }}</li> }</ul>
                      }
                    </li>
                  }
                </ul>
              }
            </section>
          }
        </article>
        <aside class="kneeboard">
          @if (practice().length) {
            <div class="board">
              <h2>Related lessons</h2>
              <ul class="practice">
                @for (e of practice(); track e.id) {
                  <li [class.done]="progress.isDone(e.id)">
                    <a [routerLink]="['/exercises', e.id]"><span class="mono">Stage {{ e.stage }}</span> {{ e.title }}</a>
                  </li>
                }
              </ul>
            </div>
          }
          @if (t.links?.length) {
            <div class="board">
              <h2>Further reading</h2>
              <ul class="practice">
                @for (l of t.links; track l.url) {
                  <li><a [href]="l.url" target="_blank" rel="noopener">{{ l.label }}</a></li>
                }
              </ul>
            </div>
          }
        </aside>
      </div>
    } @else {
      <p class="empty">Unable: no such topic. <a routerLink="/theory">Back to theory</a></p>
    }
  `,
})
export class TheoryTopicPage {
  protected readonly syllabus = inject(SyllabusService);
  readonly id = input.required<string>();
  protected readonly progress = inject(ProgressService);
  protected readonly topic = computed(() => this.syllabus.theory.find((t) => t.id === this.id()));
  protected readonly practice = computed(() => this.syllabus.exercises.filter((e) => e.theory.some((t) => t === this.topic()?.id)));
}
