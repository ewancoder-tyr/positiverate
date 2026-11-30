import { Component, computed, effect, input, output } from '@angular/core';
import { CheckResult, Mark, MarkKind, NoticeSpec } from '../api.service';
import { TaskView } from './debrief-view';
import { ChartLink, LineChart } from 'charts';

/** Which try a mark belongs to is the page's to say. */
export type TaskMark = Pick<Mark, 'kind' | 'taskId' | 'itemId' | 'value'>;

/** The student's marks come in and their changes go out: it holds no state. */
@Component({
  selector: 'app-debrief-task',
  styleUrl: './debrief-task.scss',
  imports: [LineChart],
  template: `
    <section class="debrief">
      <header>
        <h2>{{ task().spec.title }}</h2>
        <span class="result" [class.pass]="passed()">{{ verdict() }} <span class="mono">{{ task().result.score.toFixed(0) }}</span></span>
      </header>

      @if (task().result.startS !== undefined) {
        @if (task().spec.notice.length) { <h3>Student observations</h3> }
        <ul class="observations">
          @for (n of task().spec.notice; track n.id) {
            <li>
              <p>{{ n.text }}</p>
              <p class="small muted">Recorded: {{ check(n)?.actual }}</p>
              <div class="choice" role="group" [attr.aria-label]="n.text">
                <button type="button" [class.on]="mark('observation', n.id) === true" (click)="set('observation', n.id, true)">Observed</button>
                <button type="button" [class.on]="mark('observation', n.id) === false" (click)="set('observation', n.id, false)">Not observed</button>
              </div>
              @if (matchText(n); as m) { <p class="match small" [class.bad]="m.bad">{{ m.text }}</p> }
            </li>
          }
        </ul>

        <h3>Assessment</h3>
        <div class="table-scroll">
          <table class="checks">
            <thead><tr><th>Item</th><th>Standard</th><th>Recorded</th><th>Result</th></tr></thead>
            <tbody>
              @for (c of task().result.checks; track c.id) {
                <tr>
                  <th scope="row">{{ c.label }}</th>
                  <td>{{ c.expected }}</td>
                  <td>{{ c.actual }}</td>
                  @if (c.status === 'manual') {
                    <td>
                      <div class="choice tight">
                        <button type="button" [class.on]="mark('manual', c.id) === true" (click)="set('manual', c.id, true)">Yes</button>
                        <button type="button" [class.on]="mark('manual', c.id) === false" (click)="set('manual', c.id, false)">No</button>
                      </div>
                    </td>
                  } @else {
                    <td class="result" [class.pass]="c.status === 'pass'" [class.noted]="c.status === 'noted'" [class.accepted]="isWaived(c)" [class.skip]="c.status === 'not-checked'">
                      {{ isWaived(c) ? '✓ Accepted' : statusLabel(c) }}
                      @if (c.status === 'fail') {
                        <button type="button" class="waive" (click)="set('waiver', c.id, !isWaived(c))">{{ isWaived(c) ? 'Undo' : 'Accept' }}</button>
                      }
                    </td>
                  }
                </tr>
              }
            </tbody>
          </table>
        </div>

        @if (charts()) {
          <div class="charts">
            @for (c of task().charts; track c.field) {
              <app-line-chart [title]="c.label" [unit]="c.unit" [points]="c.points" [refs]="c.refs" [marks]="c.marks" [link]="link" />
            }
          </div>
        }
      } @else {
        <p class="muted">This wasn’t found in the recording. It needs at least 5 steady seconds in level flight first, then the maneuver itself.</p>
      }
    </section>
  `,
})
export class DebriefTask {
  readonly task = input.required<TaskView>();
  /** Whether the task counts as passed, with the student's marks taken into account. */
  readonly passed = input.required<boolean>();
  /** The student's marks on the try being shown. */
  readonly marks = input<Mark[]>([]);
  /** Off, the task is only the observations and the assessment. */
  readonly charts = input(true);
  readonly marked = output<TaskMark>();

  /** The task's charts cover the same stretch of the flight, so they zoom and read out together. */
  protected readonly link = new ChartLink();
  private readonly startS = computed(() => this.task().result.startS);

  constructor() {
    // Another try was flown at another time: a stretch zoomed into on the last one means nothing on this one.
    effect(() => {
      this.startS();
      this.link.window.set(null);
    });
  }

  protected verdict(): string {
    const status = this.task().result.status;
    if (status === 'not-performed') return '✗ Not flown';
    if (status === 'unfinished' && !this.passed()) return '✗ Unfinished';
    return this.passed() ? '✓ Passed' : '✗ Not passed';
  }

  protected mark(kind: MarkKind, itemId: string): boolean | undefined {
    return this.marks().find((m) => m.kind === kind && m.taskId === this.task().spec.id && m.itemId === itemId)?.value;
  }

  protected set(kind: MarkKind, itemId: string, value: boolean): void {
    this.marked.emit({ kind, taskId: this.task().spec.id, itemId, value });
  }

  protected isWaived(c: CheckResult): boolean {
    return this.mark('waiver', c.id) === true;
  }

  protected statusLabel(c: CheckResult): string {
    return c.status === 'pass' ? '✓ Pass' : c.status === 'noted' ? '✓ Noted' : c.status === 'fail' ? '✗ Fail' : 'Not checked';
  }

  /** The check that recorded what an observation is about. */
  protected check(n: NoticeSpec): CheckResult | undefined {
    return this.task().result.checks.find((c) => c.id === n.check);
  }

  /** Whether what the student says they observed agrees with what was recorded. */
  protected matchText(n: NoticeSpec): { text: string; bad: boolean } | null {
    const saw = this.mark('observation', n.id);
    if (saw === undefined) return null;
    const happened = this.check(n)?.status === 'pass';
    if (saw && happened) return { text: 'Consistent with flight data.', bad: false };
    if (saw) return { text: 'Not supported by flight data. Review the chart.', bad: true };
    if (happened) return { text: 'Present in flight data. Review the chart.', bad: true };
    return { text: 'Consistent with flight data.', bad: false };
  }
}
