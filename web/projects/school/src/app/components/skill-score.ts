import { Component, computed, input } from '@angular/core';
import { SkillStanding } from '../api/contracts';

/** The score comes from each drill's best, the form from the latest tries. */
@Component({
  selector: 'app-skill-score',
  styleUrl: './skill-score.scss',
  template: `
    <div class="top">
      <span class="name">{{ title() }}</span>
      <span class="score mono"><b>{{ score() }}</b>/100 <span class="form">· form {{ form() }}</span></span>
    </div>
    <div class="bar" role="progressbar" [attr.aria-valuenow]="score()" aria-valuemin="0" aria-valuemax="100" [attr.aria-label]="title() + ' score'"><i [style.width.%]="score()"></i></div>
    <p class="muted small">{{ flown() }} of {{ total() }} drills done{{ flown() < total() ? '. One not done yet counts as zero.' : '. Beat your best at any of them to raise it.' }}</p>
  `,
})
export class SkillScore {
  readonly title = input.required<string>();
  /** Null while it is being read, or when the server can't be reached: the score then reads as zero. */
  readonly standing = input<SkillStanding | null>();

  protected readonly score = computed(() => Math.round(this.standing()?.score ?? 0));
  /** Goes down with rust, where the best never does. */
  protected readonly form = computed(() => Math.round(this.standing()?.form ?? 0));
  protected readonly total = computed(() => this.standing()?.drills.length ?? 0);
  protected readonly flown = computed(() => this.standing()?.drills.filter((d) => d.best != null).length ?? 0);
}
