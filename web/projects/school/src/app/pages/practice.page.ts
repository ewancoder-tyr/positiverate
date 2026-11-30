import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { SkillStanding } from '../api/contracts';
import { ApiService } from '../api.service';
import { LoadingFlight } from '../components/loading-flight';
import { DrillTrend, FORM_TRIES } from '../components/drill-trend';
import { SkillScore } from '../components/skill-score';
import { SyllabusService } from '../syllabus.service';

/**
 * Precision practice: drills beside the course, each scored from 0 to 100. Nothing here is locked or required.
 * A drill restarts each time it ends, so the page shows each try's score as a trend, the latest, the best (which never goes down),
 * and the form (the average of the latest tries, which does).
 */
@Component({
  selector: 'app-practice',
  styleUrl: './practice.page.scss',
  imports: [RouterLink, DatePipe, SkillScore, LoadingFlight, DrillTrend],
  template: `
    <header class="page-head">
      <p class="eyebrow">Optional · beside the course</p>
      <h1>Precision practice</h1>
      <p class="lede">
        Short drills that each train one movement of the hands or feet until it is automatic, scored from 0 to 100 on how exactly you did it.
        Each starts again by itself when it ends, so fly it over and over and watch the number. Nothing here is required and nothing is locked.
      </p>
    </header>

    @if (offline()) { <p class="problem">The server isn’t running, so your scores can’t be read right now.</p> }

    @for (s of skills(); track s.id) {
      <section class="panel skill">
        <app-skill-score [title]="s.title" [standing]="s.standing" />
        <p class="muted summary">{{ s.summary }}</p>

        @if (!standings() && !offline()) { <app-loading-flight label="Standby, reading your scores." /> }

        @for (l of s.lessons; track l.id) {
          <div class="lesson" [id]="'ex-' + l.id">
            <div class="lesson-head">
              <div>
                <h2>{{ l.title }}</h2>
                <p class="muted small">{{ l.tagline }}</p>
              </div>
              <a class="primary" [routerLink]="['/exercises', l.id]">Practice →</a>
            </div>
            <ul class="drills">
              @for (d of l.drills; track d.id) {
                <li>
                  <span class="drill-title">{{ d.title }}</span>
                  @if (d.best !== null) {
                    <span class="muted small">{{ d.tries }} {{ d.tries === 1 ? 'try' : 'tries' }} · best on {{ d.bestAt | date: 'MMM d' }}</span>
                    <app-drill-trend [history]="d.history" />
                    <span class="numbers mono">
                      <span class="small muted">Latest</span> <b class="latest">{{ d.latest?.toFixed(0) }}</b>
                      <span class="small muted">Form</span> <b class="form">{{ d.form?.toFixed(0) }}</b>
                      <span class="small muted">Best</span> <b class="best" [class.high]="d.best >= 90">{{ d.best.toFixed(0) }}</b>
                    </span>
                  } @else {
                    <span class="muted small">Not done yet</span>
                    <span class="numbers mono"><b class="best none">–</b></span>
                  }
                </li>
              }
            </ul>
          </div>
        }
      </section>
    }

    <p class="muted small how">
      A try’s score is the average of what was measured in it: how straight, how even, how little it overshot. A try counts once the drill is done to its end
      with no step skipped. Form is the average of your latest {{ formTries }} tries, and goes down when you get rusty; best never does. A skill’s score is the average of its drills’ best,
      with a drill not done yet counting as zero.
    </p>
  `,
})
export class PracticePage {
  private readonly syllabus = inject(SyllabusService);
  protected readonly standings = signal<SkillStanding[] | null>(null);
  protected readonly offline = signal(false);
  protected readonly formTries = FORM_TRIES;

  protected readonly skills = computed(() =>
    this.syllabus.skills.map((skill) => {
      const standing = this.standings()?.find((s) => s.skillId === skill.id) ?? null;
      const lessons = skill.lessons.map((id) => this.syllabus.exerciseById(id)).filter((l) => !!l).map((lesson) => ({
        ...lesson,
        drills: (this.syllabus.spec(lesson.id)?.parts ?? []).map((part) => {
          const drill = standing?.drills.find((d) => d.exerciseId === lesson.id && d.partId === part.id);
          return {
            id: part.id, title: part.title || lesson.title, best: drill?.best ?? null, bestAt: drill?.bestAt, tries: drill?.tries ?? 0,
            latest: drill?.latest, form: drill?.form, history: drill?.history ?? [],
          };
        }),
      }));
      return { ...skill, standing, lessons };
    }),
  );

  constructor() {
    const api = inject(ApiService);
    api.practice().then((s) => this.standings.set(s), () => this.offline.set(true));
  }
}
