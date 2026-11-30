import { Component, ElementRef, computed, inject, input, output } from '@angular/core';
import { Range } from './chart-scale';

/** The strip under a zoomed chart: the handle is the stretch on show, and sliding it moves the chart along. */
@Component({
  selector: 'app-chart-pan',
  template: `
    @if (window()) {
      <div class="handle" [style.left.%]="left()" [style.width.%]="width()" title="Drag to move along the recording"
        (pointerdown)="grab($event)" (pointermove)="drag($event)" (pointerup)="grabbed = null" (pointercancel)="grabbed = null"></div>
    }
  `,
  styleUrl: './chart-pan.scss',
  host: { '[class.zoomed]': '!!window()' },
})
export class ChartPan {
  readonly whole = input.required<Range>();
  /** Null when the chart is not zoomed, which leaves the strip empty. */
  readonly window = input.required<Range | null>();
  readonly moved = output<Range>();

  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  /** The pointer's position and the stretch on show when the handle was caught. */
  protected grabbed: { x: number; window: Range } | null = null;

  private readonly span = computed(() => this.whole()[1] - this.whole()[0] || 1);
  protected readonly left = computed(() => (((this.window()?.[0] ?? 0) - this.whole()[0]) / this.span()) * 100);
  protected readonly width = computed(() => { const w = this.window(); return w ? ((w[1] - w[0]) / this.span()) * 100 : 0; });

  protected grab(event: PointerEvent): void {
    const window = this.window();
    if (!window) return;
    (event.target as HTMLElement).setPointerCapture(event.pointerId);
    this.grabbed = { x: event.clientX, window };
  }

  protected drag(event: PointerEvent): void {
    if (!this.grabbed) return;
    const [from, to] = this.grabbed.window;
    const shift = ((event.clientX - this.grabbed.x) / (this.host.nativeElement.clientWidth || 1)) * this.span();
    const start = Math.min(Math.max(from + shift, this.whole()[0]), this.whole()[1] - (to - from));
    this.moved.emit([start, start + (to - from)]);
  }
}
