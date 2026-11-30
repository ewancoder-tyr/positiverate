import { Component, computed, input } from '@angular/core';
import { DrillTry } from '../api/contracts';

/** How many of the latest tries the trend draws. */
export const TREND_TRIES = 20;

/** A drill's form is the average of this many of the latest tries. Kept in step with the server's PracticeService.FormTries. */
export const FORM_TRIES = 5;

/** A drill's latest scores, oldest on the left. The dashed line is 70, a score on the limit. */
@Component({
  selector: 'app-drill-trend',
  styleUrl: './drill-trend.scss',
  template: `
    @if (points(); as p) {
      <svg viewBox="0 0 100 30" preserveAspectRatio="none" role="img" [attr.aria-label]="label()">
        <line class="limit" x1="0" x2="100" y1="9.4" y2="9.4" />
        @if (p.length > 1) {
          <polyline [attr.points]="line()" />
        }
        @for (q of p; track $index; let last = $last) {
          <circle [class.last]="last" [attr.cx]="q.x" [attr.cy]="q.y" r="1.6" />
        }
      </svg>
    }
  `,
})
export class DrillTrend {
  readonly history = input.required<DrillTry[]>();

  protected readonly points = computed(() => {
    const scores = this.history()
      .slice(-TREND_TRIES)
      .map((t) => t.score);
    if (!scores.length) return null;
    const step = scores.length > 1 ? 96 / (scores.length - 1) : 0;
    return scores.map((s, i) => ({
      x: 2 + i * step,
      y: 29 - (Math.max(0, Math.min(100, s)) * 28) / 100,
    }));
  });

  protected readonly line = computed(() =>
    (this.points() ?? []).map((p) => `${p.x.toFixed(1)},${p.y.toFixed(1)}`).join(' '),
  );

  protected readonly label = computed(
    () =>
      `Latest tries: ${this.history()
        .slice(-TREND_TRIES)
        .map((t) => t.score.toFixed(0))
        .join(', ')}`,
  );
}
