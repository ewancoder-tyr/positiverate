import { Component, computed, effect, inject, input } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Crumbs } from '../components/crumbs';
import { MasteryLadder } from '../components/mastery-ladder';
import { ExamMarks } from '../exam-marks.service';
import { EXAM_LABEL, KIND_LABELS, ListState, PlanKind } from '../list-state.service';
import { ControlService } from '../control.service';
import { masteryTitle } from '../mastery';
import { MasteryService } from '../mastery.service';
import { ProgressService } from '../progress.service';
import { SyllabusService } from '../syllabus.service';
import { SHOW_THEORY } from '../features';

const FILTERS: { value: PlanKind; label: string }[] = [
  { value: 'effect', label: 'Demonstrations' },
  { value: 'maneuver', label: 'Maneuvers' },
  { value: 'ground', label: 'Ground' },
  { value: 'drill', label: 'Knowledge' },
  { value: 'study', label: 'Reading' },
];

@Component({
  selector: 'app-stage',
  styleUrl: './stage.page.scss',
  imports: [RouterLink, Crumbs, MasteryLadder],
  template: `
    @if (stage(); as s) {
      <app-crumbs [trail]="[{ label: 'Flight plan', link: '/plan' }, { label: 'Stage ' + s.number }]" />
      <header class="page-head">
        <p class="eyebrow">Stage {{ s.number }} of {{ stageCount }} · {{ s.done }} of {{ s.total }} lessons done</p>
        <h1>{{ s.title }}</h1>
        <p class="lede">{{ s.summary }}</p>
        <div class="bar stage-bar" role="progressbar" [attr.aria-valuenow]="s.done" aria-valuemin="0" [attr.aria-valuemax]="s.total"><i [style.width.%]="(s.done / s.total) * 100"></i></div>
        @if (rank(); as r) {
          <p class="stage-rank small">
            <app-mastery-ladder compact [standing]="r.standing" />
            @if (r.title) { <b>Stage rank: {{ r.title }}</b> } @else { <span class="muted">No stage rank yet</span> }
          </p>
        }
      </header>

      <div class="filters">
        @if (filters().length) {
          <div class="seg" role="group" aria-label="Filter by type">
            @for (f of filters(); track f.value) {
              <button type="button" [class.on]="kind() === f.value" [attr.aria-pressed]="kind() === f.value" (click)="list.planKind.set(f.value)">{{ f.label }}</button>
            }
          </div>
        }
        <label class="toggle"><input type="checkbox" [checked]="hideDone()" (change)="hideDone.set(!hideDone())" /> Hide done</label>
      </div>

      @for (sec of s.sections; track sec.id) {
        <section class="section" [id]="'section-' + sec.id">
          <div class="section-head">
            <h2><span class="mono">{{ sec.index }}</span> {{ sec.title }} <span class="mono muted small">{{ sec.done }}/{{ sec.total }}</span></h2>
            <p class="muted small">{{ sec.summary }}@if (showTheory) { Theory: @for (t of sec.topics; track t.id; let last = $last) {<a class="inline" [routerLink]="['/theory', t.id]">{{ t.title }}</a>{{ last ? '' : ', ' }}} }</p>
          </div>
          <ul class="log">
            @for (e of sec.visible; track e.id) {
              @let locked = progress.isLocked(e.id);
              <li [id]="'ex-' + e.id" [class.milestone]="e.kind === 'milestone'" [class.done]="progress.isDone(e.id)" [class.locked]="locked" [class.here]="fragment() === 'ex-' + e.id">
                @if (locked) {
                  <div class="row">
                    <span class="mono code">{{ e.code }}</span>
                    <span class="log-main">
                      <span class="log-title">{{ e.title }}</span>
                      <span class="muted small">{{ e.tagline }}</span>
                    </span>
                    <span class="chip">Locked</span>
                  </div>
                } @else {
                  <a [routerLink]="['/exercises', e.id]">
                    <span class="mono code">{{ e.code }}</span>
                    <span class="log-main">
                      <span class="log-title">{{ e.title }}</span>
                      <span class="muted small">{{ e.tagline }}</span>
                    </span>
                    <span class="chip" [class.effect]="e.kind === 'effect'">{{ e.exam ? examLabel : labels[e.kind] }}</span>
                  </a>
                }
                <!-- On every row, so the kind chips line up whether or not a lesson has a rank. -->
                @if (mastery.shown()) { <span class="rank">@if (mastery.hasLadder(e.id)) { <app-mastery-ladder compact [standing]="mastery.of(e.id)" /> }</span> }
                <button type="button" class="check" [disabled]="locked || control.readOnly() || (!!e.exam && !progress.isDone(e.id))" [class.on]="progress.isDone(e.id)" [class.partly]="!!e.exam && exams.missedSome(e.exam)" [attr.title]="e.exam && exams.missedSome(e.exam) ? 'Passed with questions missed' : null" [attr.aria-pressed]="progress.isDone(e.id)" [attr.aria-label]="'Mark ' + e.title + ' as done'" (click)="progress.toggle(e.id)">
                  <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3 8.5l3.2 3.2L13 4.8" /></svg>
                </button>
              </li>
            }
          </ul>
        </section>
      } @empty {
        <p class="muted empty">Nothing left to show with these filters.</p>
      }

      <nav class="pager">
        @if (neighbor(-1); as p) { <a [routerLink]="['/plan', p.number]">← Stage {{ p.number }}: {{ p.title }}</a> } @else { <a routerLink="/plan">← Flight plan</a> }
        @if (neighbor(1); as n) { <a [routerLink]="['/plan', n.number]">Stage {{ n.number }}: {{ n.title }} →</a> }
      </nav>
    } @else {
      <p class="empty">Unable: that stage isn’t on the flight plan. <a routerLink="/plan">Back to the flight plan</a></p>
    }
  `,
})
export class StagePage {
  protected readonly showTheory = SHOW_THEORY;
  private readonly syllabus = inject(SyllabusService);
  readonly stageNumber = input.required<string>();
  protected readonly progress = inject(ProgressService);
  protected readonly control = inject(ControlService);
  protected readonly mastery = inject(MasteryService);
  protected readonly rank = computed(() => {
    const standing = this.mastery.shown() ? this.mastery.ofStage(Number(this.stageNumber())) : null;
    return standing && { standing, title: standing.level ? masteryTitle(standing) : null };
  });

  protected readonly exams = inject(ExamMarks);

  constructor() {
    this.mastery.refresh();
    effect(() => {
      const stage = Number(this.stageNumber());
      for (const lesson of this.syllabus.exercises) if (lesson.stage === stage && lesson.exam) this.exams.refresh(lesson.exam);
    });
  }
  /** Outlives the page, so coming back finds the list as it was left. */
  protected readonly list = inject(ListState);
  /** 'all' in a stage that has no lessons of the chosen kind. */
  protected readonly kind = computed<PlanKind>(() => (this.filters().some((f) => f.value === this.list.planKind()) ? this.list.planKind() : 'all'));
  protected readonly hideDone = this.list.planHideDone;
  /** The lesson or section the student came back from, which is highlighted. */
  protected readonly fragment = toSignal(inject(ActivatedRoute).fragment);
  protected readonly stageCount = this.syllabus.stages.length;
  protected readonly labels = KIND_LABELS;
  protected readonly examLabel = EXAM_LABEL;
  /** Only the kinds of lesson this stage has, and none when it has a single kind. */
  protected readonly filters = computed<{ value: PlanKind; label: string }[]>(() => {
    const stage = Number(this.stageNumber());
    const kinds = FILTERS.filter((f) => this.syllabus.exercises.some((e) => e.stage === stage && e.kind === f.value));
    return kinds.length > 1 ? [{ value: 'all', label: 'All' }, ...kinds] : [];
  });

  protected readonly stage = computed(() => {
    const stage = this.syllabus.stages.find((s) => String(s.number) === this.stageNumber());
    if (!stage) return undefined;
    const sections = stage.sections.map((section, i) => {
      const all = this.syllabus.exercises.filter((e) => e.section === section.id);
      return {
        ...section,
        index: i + 1,
        topics: this.syllabus.topics(section.theory),
        visible: all.filter((e) => (this.kind() === 'all' || e.kind === this.kind()) && !(this.hideDone() && this.progress.isDone(e.id))),
        total: all.length,
        done: all.filter((e) => this.progress.isDone(e.id)).length,
      };
    });
    return {
      number: stage.number,
      title: stage.title,
      summary: stage.summary,
      sections: sections.filter((s) => s.visible.length > 0),
      total: sections.reduce((n, s) => n + s.total, 0),
      done: sections.reduce((n, s) => n + s.done, 0),
    };
  });

  protected neighbor(step: number) {
    return this.syllabus.stages.find((s) => s.number === Number(this.stageNumber()) + step);
  }
}
