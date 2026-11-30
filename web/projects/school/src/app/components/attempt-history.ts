import { Component, computed, effect, inject, input, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService, Comparison, ExerciseSpec } from '../api.service';
import { ChartLink, ChartSeries, LineChart } from 'charts';

@Component({
  selector: 'app-attempt-history',
  imports: [LineChart, RouterLink],
  template: `
    @if (data()?.count; as count) {
      <section>
        <h2>Your attempts</h2>
        <div class="stats ruled">
          <div><span class="eyebrow">Attempts</span><b class="mono">{{ count }}</b></div>
          <div><span class="eyebrow">Best</span><b class="mono">{{ data()?.best?.toFixed(0) }}</b></div>
          <div><span class="eyebrow">Median</span><b class="mono">{{ data()?.median?.toFixed(0) }}</b></div>
          <div><span class="eyebrow">Worst</span><b class="mono">{{ data()?.worst?.toFixed(0) }}</b></div>
        </div>
        <p class="links-row small">
          @for (a of data()?.attempts; track a.id) { <a [routerLink]="['/attempts', a.id]">{{ a.label }} debrief</a> }
        </p>
        @for (group of overlays(); track group.taskId) {
          <h3>{{ group.title }}</h3>
          <div class="charts">
            @for (c of group.charts; track c.field) {
              <app-line-chart [title]="c.label" [unit]="c.unit" [series]="c.series" [link]="group.link" />
            }
          </div>
        }
      </section>
    }
  `,
})
export class AttemptHistory {
  readonly spec = input.required<ExerciseSpec>();
  private readonly api = inject(ApiService);
  protected readonly data = signal<Comparison | null>(null);

  protected readonly overlays = computed(() => {
    const entries = this.data()?.attempts ?? [];
    return this.spec().tasks.map((task) => ({
      taskId: task.id,
      title: task.title,
      // A task's charts cover the same stretch, so they zoom and read out together.
      link: new ChartLink(),
      charts: this.spec().focus.map((f) => ({
        field: f.field,
        label: f.label,
        unit: f.unit,
        series: entries
          .filter((e) => e.tasks[task.id]?.[f.field]?.length)
          .map((e): ChartSeries => ({ label: `${e.label} ${e.score.toFixed(0)}`, points: e.tasks[task.id][f.field] })),
      })).filter((c) => c.series.length > 0),
    })).filter((g) => g.charts.length > 0);
  });

  constructor() {
    effect(() => {
      this.api.compare(this.spec().exerciseId).then((d) => this.data.set(d), () => this.data.set(null));
    });
  }
}
