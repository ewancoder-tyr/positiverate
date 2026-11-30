import { Component, computed, inject, input, signal } from '@angular/core';
import { ApiService } from '../api.service';

/** The best counts the recordings before this one, read once, and the tries flown since. */
@Component({
  selector: 'app-drill-scoreline',
  styleUrl: './drill-scoreline.scss',
  template: `
    <p class="scoreline mono">
      @if (last() !== null) {
        <span
          ><span class="small muted">Last</span> <b class="last">{{ last()!.toFixed(0) }}</b></span
        >
        <span
          ><span class="small muted">Best</span> <b class="best">{{ best()!.toFixed(0) }}</b></span
        >
        <span class="small muted"
          >{{ scores().length }} {{ scores().length === 1 ? 'try' : 'tries' }} this time</span
        >
      } @else if (earlierBest() !== null) {
        <span
          ><span class="small muted">Best</span>
          <b class="best">{{ earlierBest()!.toFixed(0) }}</b></span
        >
        <span class="small muted">Beat it. The drill starts again by itself when it ends.</span>
      } @else {
        <span class="small muted"
          >The drill starts again by itself when it ends, with your score.</span
        >
      }
    </p>
  `,
})
export class DrillScoreline {
  readonly exerciseId = input.required<string>();
  readonly partId = input.required<string>();
  /** The scores of the tries at this drill in the recording so far, oldest first. */
  readonly scores = input.required<number[]>();

  private readonly standings = signal<{ exerciseId: string; partId: string; best?: number }[]>([]);

  protected readonly last = computed(() => this.scores().at(-1) ?? null);
  protected readonly earlierBest = computed(
    () =>
      this.standings().find((d) => d.exerciseId === this.exerciseId() && d.partId === this.partId())
        ?.best ?? null,
  );
  protected readonly best = computed(() => Math.max(this.earlierBest() ?? 0, ...this.scores()));

  constructor() {
    inject(ApiService)
      .practice()
      .then(
        (skills) => this.standings.set(skills.flatMap((s) => s.drills)),
        () => undefined,
      );
  }
}
