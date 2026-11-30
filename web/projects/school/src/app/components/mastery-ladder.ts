import { Component, computed, input } from '@angular/core';
import { CAPTAIN, LEVELS, MasteryStanding, TOP_LEVEL, masteryTitle } from '../mastery';

@Component({
  selector: 'app-mastery-ladder',
  styleUrl: './mastery-ladder.scss',
  host: { '[class.compact]': 'compact()', '[attr.title]': 'compact() ? (standing().level ? title() + ". " : "") + next() : null' },
  template: `
    <span class="pips" role="img" [attr.aria-label]="'Mastery level ' + standing().level">
      @for (n of steps; track n) { <i [class.on]="n <= standing().level" [class.captain]="standing().captain"></i> }
    </span>
    @if (!compact()) {
      <span class="title" [class.captain]="standing().captain">✓ {{ title() }}</span>
      <span class="muted small">{{ next() }}</span>
    }
  `,
})
export class MasteryLadder {
  readonly standing = input.required<MasteryStanding>();
  /** Only the pips, for a row in a list. The title is then the tooltip. */
  readonly compact = input(false, { transform: (value: boolean | string) => value !== false });

  protected readonly steps = LEVELS.slice(1).map((_, i) => i + 1);
  protected readonly title = computed(() => masteryTitle(this.standing()));
  /** What is above the level reached. Never worded as a fraction of the lesson: the lesson is passed whatever the level. */
  protected readonly next = computed(() => {
    const { level, captain } = this.standing();
    if (level < TOP_LEVEL) return `Next level: ${LEVELS[level + 1].title}`;
    return captain ? 'Flown flawlessly' : `The top level. Flawless, it is ${CAPTAIN}`;
  });
}
