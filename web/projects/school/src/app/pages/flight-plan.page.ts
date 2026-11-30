import { Component, computed, inject } from '@angular/core';
import { RouterLink } from '@angular/router';
import { MasteryLadder } from '../components/mastery-ladder';
import { PlaneGlyph } from 'ui';
import { WipMark } from '../components/wip-mark';
import { masteryTitle } from '../mastery';
import { MasteryService } from '../mastery.service';
import { ProgressService } from '../progress.service';
import { SyllabusService } from '../syllabus.service';

@Component({
  selector: 'app-flight-plan',
  styleUrl: './flight-plan.page.scss',
  imports: [RouterLink, MasteryLadder, PlaneGlyph, WipMark],
  template: `
    <section class="hero">
      <div>
        <p class="eyebrow">{{ course }}@if (unfinished) { <app-wip-mark /> } · {{ aircraft }}</p>
        <h1>Flight plan</h1>
        <p class="lede">{{ stages().length }} {{ stages().length === 1 ? 'stage' : 'stages' }}. {{ about.intro }}</p>
      </div>
      @if (progress.nextUp(); as next) {
        <a class="next" [routerLink]="['/exercises', next.id]">
          <span class="eyebrow">Next up · Stage {{ next.stage }}</span>
          <span class="next-title"><span class="mono">{{ next.code }}</span> {{ next.title }}</span>
          <span class="muted">{{ next.tagline }}</span>
          <span class="next-go">Open the lesson <app-plane-glyph /></span>
        </a>
      } @else {
        <div class="next"><span class="next-title">All {{ progress.total }} lessons logged.</span></div>
      }
    </section>

    <ol class="stage-list">
      @for (s of stages(); track s.number) {
        <li [class.complete]="s.done === s.total" [class.current]="s.number === currentStage()">
          <a [routerLink]="['/plan', s.number]">
            <span class="fix big mono">{{ s.number }}</span>
            <span class="stage-body">
              <span class="stage-top">
                <b>{{ s.title }}</b>
                <span class="stage-standing">
                  @if (s.rank; as r) { <app-mastery-ladder compact [standing]="r" /> }
                  <span class="mono small" [class.muted]="s.done !== s.total">{{ s.done === s.total ? '✓ ' + s.standing : s.done + '/' + s.total }}</span>
                </span>
              </span>
              <span class="muted">{{ s.summary }}</span>
              <span class="bar"><i [style.width.%]="(s.done / s.total) * 100"></i></span>
              <span class="stage-sections small">
                @for (sec of s.sections; track sec.id) {
                  <span [class.done]="sec.done === sec.total">{{ sec.title }}</span>
                }
              </span>
            </span>
            <span class="stage-go" aria-hidden="true">→</span>
          </a>
        </li>
      }
    </ol>

    @if (about.later) { <p class="muted small plan-later">{{ about.later }}</p> }
    <p class="muted small">New to flying? Read the <a class="inline" routerLink="/welcome">getting started guide</a>.@if (about.links?.length) { These free resources go deeper: }</p>
    @if (about.links?.length) {
      <div class="links-row small">
        @for (r of about.links; track r.label) {
          <a [href]="r.url" target="_blank" rel="noopener">{{ r.label }} ↗</a>
        }
      </div>
    }
  `,
})
export class FlightPlanPage {
  private readonly syllabus = inject(SyllabusService);
  protected readonly course = this.syllabus.manifest?.title ?? '';
  protected readonly unfinished = !!this.syllabus.manifest?.unfinished;
  protected readonly aircraft = this.syllabus.aircraftName;
  protected readonly about = this.syllabus.course;
  protected readonly progress = inject(ProgressService);
  private readonly mastery = inject(MasteryService);

  protected readonly stages = computed(() =>
    this.syllabus.stages.map((stage) => {
      const sections = stage.sections.map((section) => {
        const all = this.syllabus.exercises.filter((e) => e.section === section.id);
        return { id: section.id, title: section.title, total: all.length, done: all.filter((e) => this.progress.isDone(e.id)).length };
      });
      return {
        number: stage.number,
        title: stage.title,
        summary: stage.summary,
        sections,
        total: sections.reduce((n, s) => n + s.total, 0),
        done: sections.reduce((n, s) => n + s.done, 0),
        // The rank of its least-practiced lesson.
        rank: this.mastery.shown() ? this.mastery.ofStage(stage.number) : null,
      };
    }).map((stage) => {
      // A finished stage is named by its rank, as on its own page. Ticked off without a passed recording, it is only "Complete".
      return { ...stage, standing: stage.rank?.level ? masteryTitle(stage.rank) : 'Complete' };
    }),
  );
  protected readonly currentStage = computed(() => this.progress.nextUp()?.stage);

  constructor() {
    this.mastery.refresh();
  }
}
