import { Component, computed, input } from '@angular/core';
import { LEVELS, TOP_LEVEL, tighter } from '../mastery';

/**
 * Shown only above level 1. A level above 1 is flown only once the lesson is passed, so in flight it is always optional.
 * The debrief shows it too, for the level the recording was flown at.
 */
@Component({
  selector: 'app-level-badge',
  styleUrl: './level-badge.scss',
  host: { '[class.top]': 'level() >= top' },
  template: `
    <span class="pips" aria-hidden="true">@for (n of steps; track n) { <i [class.on]="n <= level()"></i> }</span>
    <span class="name">@if (optional()) {Optional · }Level {{ level() }} · {{ title() }}</span>
    <span class="note">{{ note() }}</span>
  `,
})
export class LevelBadge {
  readonly level = input.required<number>();
  /** True in flight. A debrief only names the level. */
  readonly optional = input(true);

  protected readonly top = TOP_LEVEL;
  protected readonly steps = Array.from({ length: TOP_LEVEL }, (_, i) => i + 1);
  protected readonly title = computed(() => LEVELS[this.level()]?.title ?? '');
  protected readonly note = computed(() => (this.level() >= TOP_LEVEL ? `${tighter(this.level())}, result in the debrief` : tighter(this.level())));
}
