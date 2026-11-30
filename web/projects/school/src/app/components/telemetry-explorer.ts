import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { ApiService } from '../api.service';
import { ChartLink, ChartPoint, LineChart } from 'charts';

/** "airspeedKt" as "Airspeed kt". */
function humanize(field: string): string {
  const text = field.replace(/([A-Z])/g, ' $1').toLowerCase();
  return text.charAt(0).toUpperCase() + text.slice(1);
}

@Component({
  selector: 'app-telemetry-explorer',
  imports: [LineChart],
  template: `
    <details class="debrief all-telemetry">
      <summary>All recorded telemetry ({{ fields().length }} fields)</summary>
      <p class="muted small">Select any field to chart it across the whole recording. The charts zoom together.</p>
      <div class="field-list">
        @for (f of fields(); track f) {
          <button type="button" [class.on]="charted()[f]" (click)="toggle(f)">{{ label(f) }}</button>
        }
      </div>
      <div class="charts">
        @for (f of chartedFields(); track f) {
          <app-line-chart [title]="label(f)" unit="" [points]="charted()[f]" [link]="link" />
        }
      </div>
    </details>
  `,
  styleUrl: './telemetry-explorer.scss',
})
export class TelemetryExplorer {
  readonly attemptId = input.required<string>();
  readonly fields = input.required<string[]>();

  private readonly api = inject(ApiService);
  protected readonly charted = signal<Record<string, ChartPoint[]>>({});
  protected readonly chartedFields = computed(() => Object.keys(this.charted()));
  protected readonly label = humanize;
  /** Every chart here covers the whole recording, so they zoom and read out together. */
  protected readonly link = new ChartLink();

  constructor() {
    // Another recording has other readings.
    effect(() => {
      this.attemptId();
      this.charted.set({});
      this.link.window.set(null);
    });
  }

  protected async toggle(field: string): Promise<void> {
    const current = { ...this.charted() };
    if (current[field]) {
      delete current[field];
      this.charted.set(current);
      return;
    }
    const points = await this.api.series(this.attemptId(), field);
    const origin = points[0]?.t ?? 0;
    this.charted.set({ ...this.charted(), [field]: points.map((p) => ({ t: p.t - origin, v: p.v })) });
  }
}
