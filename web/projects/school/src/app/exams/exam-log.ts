import { DatePipe } from '@angular/common';
import { Component, input, output } from '@angular/core';
import { SittingEntry, callNumber, clock } from './exam';

@Component({
  selector: 'app-exam-log',
  imports: [DatePipe],
  styleUrl: './exam-log.scss',
  template: `
    <h3 class="placard">Sittings</h3>
    <ol>
      @for (s of sittings(); track s.id; let i = $index) {
        <li>
          <button type="button" [class.passed]="s.passed" [disabled]="busy()" (click)="opened.emit(s.id)">
            <span class="n">#{{ number(sittings().length - i) }}</span>
            <span class="when">{{ s.takenAt | date: 'MMM d, y · HH:mm' }}</span>
            <span class="figure">{{ s.correct }}/{{ s.total }}</span>
            <span class="figure">{{ s.percent }}%</span>
            <span class="figure time">{{ s.seconds === undefined ? '' : clock(s.seconds) }}</span>
            <span class="outcome">{{ s.passed ? 'Pass' : 'Fail' }}</span>
          </button>
        </li>
      }
    </ol>
  `,
})
export class ExamLog {
  /** The latest first. */
  readonly sittings = input.required<SittingEntry[]>();
  readonly busy = input(false);
  /** The id of the sitting whose line was pressed. */
  readonly opened = output<string>();

  protected readonly clock = clock;
  protected readonly number = callNumber;
}
