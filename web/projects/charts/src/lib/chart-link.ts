import { signal } from '@angular/core';
import { Range } from './chart-scale';

/** Charts given the same link zoom and move together, and read out the same moment. */
export class ChartLink {
  /** Null for all of it. */
  readonly window = signal<Range | null>(null);
  /** Null when the pointer is over none of the charts. */
  readonly hoverT = signal<number | null>(null);
}
