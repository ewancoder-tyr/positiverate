import { Component, DestroyRef, ElementRef, afterNextRender, computed, inject, input, signal, viewChild } from '@angular/core';
import { ChartLink } from './chart-link';
import { ChartPan } from './chart-pan';
import { ChartPoint, Range, decimalsOf, fitWindow, formatTime, formatValue, nearest, ticks, timeStep, valueAxis, within } from './chart-scale';

export type { ChartPoint } from './chart-scale';
export interface ChartRef { value: number; label: string; }
export interface ChartMark { t: number; label: string; }
export interface ChartSeries { label: string; points: ChartPoint[]; }

const PLOT_HEIGHT = 170;
/** Two rows of labels above the plot where the chart has marks, a little air where it has none. */
const TOP_WITH_MARKS = 36;
const TOP = 10;
const AXIS = 24;
const LEFT = 56;
const COLORS = ['#2b93d6', '#c27f12', '#b55fc0'];
const SINGLE_COLOR = '#74c6ea';
const LABEL_GAP = 14;
/** A press that moves less than this is a click, not a stretch to zoom into. */
const DRAG_PX = 6;
/** Two presses this close in time and place are a double-click, or a double tap. */
const DOUBLE_MS = 400;
let charts = 0;

/**
 * One measure against time. Different measures are stacked as separate charts, never on a second axis.
 * The value axis fits the stretch zoomed into.
 */
@Component({
  selector: 'app-line-chart',
  styleUrl: './line-chart.scss',
  imports: [ChartPan],
  template: `
    <figure>
      <figcaption>
        <span class="name">{{ title() }}@if (unit()) { <span class="unit">{{ unit() }}</span> }</span>
        <span class="side mono">
          @if (stats(); as s) {
            <span>min <b>{{ value(s.min) }}</b></span><span>avg <b>{{ value(s.mean) }}</b></span><span>max <b>{{ value(s.max) }}</b></span>
          }
          @if (zoomed()) {
            <span class="range">{{ time(xWindow()[0]) }} to {{ time(xWindow()[1]) }}</span>
            <button type="button" class="reset" (click)="reset()">Reset zoom</button>
          }
        </span>
      </figcaption>
      @if (multi()) {
        <ul class="chart-legend small">
          @for (s of allSeries(); track s.label; let i = $index) { <li><i [style.background]="color(i)"></i>{{ s.label }}</li> }
        </ul>
      }
      <div #box class="chart-box" tabindex="0" role="group" [attr.aria-label]="summary()" [class.selecting]="selection()"
        (pointerdown)="press($event)" (pointermove)="move($event)" (pointerup)="release()" (pointercancel)="cancel()" (pointerleave)="leave()"
        (wheel)="wheel($event)" (keydown)="key($event)">
        <svg [attr.width]="width()" [attr.height]="height()" aria-hidden="true">
          <defs><clipPath [attr.id]="clipId"><rect [attr.x]="left" [attr.y]="top() - 2" [attr.width]="plotWidth()" [attr.height]="plotHeight + 4" /></clipPath></defs>
          @for (y of yTicks(); track y) {
            <line class="grid" [attr.x1]="left" [attr.x2]="plotRight()" [attr.y1]="sy(y)" [attr.y2]="sy(y)" />
            <text class="tick" [attr.x]="left - 8" [attr.y]="sy(y) + 4" text-anchor="end">{{ tick(y) }}</text>
          }
          @for (x of xTicks(); track x) {
            <line class="grid upright" [attr.x1]="sx(x)" [attr.x2]="sx(x)" [attr.y1]="top()" [attr.y2]="plotBottom() + 4" />
            <text class="tick" [attr.x]="sx(x)" [attr.y]="plotBottom() + 17" text-anchor="middle">{{ axisTime(x) }}</text>
          }
          <path class="frame" [attr.d]="frame()" />
          @for (r of refLines(); track r.label) {
            <line class="ref" [attr.x1]="left" [attr.x2]="plotRight()" [attr.y1]="r.y" [attr.y2]="r.y" />
            <text class="ref-label" [attr.x]="plotRight() - 4" [attr.y]="r.labelY" text-anchor="end">{{ r.label }}</text>
          }
          @for (m of shownMarks(); track m.label) {
            <line class="mark-line" [attr.x1]="m.x" [attr.x2]="m.x" [attr.y1]="m.y + 4" [attr.y2]="plotBottom()" />
            <text class="mark-label" [attr.x]="m.x + (m.flip ? -4 : 4)" [attr.y]="m.y" [attr.text-anchor]="m.flip ? 'end' : 'start'">{{ m.label }}</text>
          }
          <g [attr.clip-path]="'url(#' + clipId + ')'">
            @for (p of paths(); track $index) {
              <path class="series" [attr.d]="p" [style.stroke]="color($index)" />
            }
          </g>
          @if (multi()) {
            @for (l of endLabels(); track l.label) {
              <text class="end-label" [attr.x]="plotRight() + 6" [attr.y]="l.y">{{ l.label }}</text>
            }
          }
          @if (selection(); as s) {
            <rect class="selection" [attr.x]="sx(s[0])" [attr.y]="top()" [attr.width]="sx(s[1]) - sx(s[0])" [attr.height]="plotHeight" />
          }
          @if (hoverRows(); as rows) {
            <line class="crosshair" [attr.x1]="sx(rows[0].point.t)" [attr.x2]="sx(rows[0].point.t)" [attr.y1]="top()" [attr.y2]="plotBottom()" />
            @for (r of rows; track r.label) {
              <circle class="dot" [attr.cx]="sx(r.point.t)" [attr.cy]="sy(r.point.v)" r="4.5" [style.fill]="color(r.index)" />
            }
          }
        </svg>
        @if (selection(); as s) {
          <div class="tip mono" [style.left.px]="sx(s[0]) + 6" [style.top.px]="top() + 6">{{ time(s[0]) }} to {{ time(s[1]) }}</div>
        } @else if (hoverRows(); as rows) {
          <div class="tip mono" [style.left.px]="tipLeft(rows[0].point.t)" [style.right.px]="tipRight(rows[0].point.t)" [style.top.px]="top() + 6">
            <span class="when">{{ time(rows[0].point.t) }}</span>
            @for (r of rows; track r.label) {
              <div>@if (multi()) { <i [style.background]="color(r.index)"></i> }<b>{{ value(r.point.v) }}</b> {{ unit() }}@if (multi()) { <span class="who">{{ r.label }}</span> }</div>
            }
          </div>
        }
      </div>
      <app-chart-pan [style.margin-left.px]="left" [style.margin-right.px]="right()" [whole]="xWhole()" [window]="zoomed() ? xWindow() : null" (moved)="show($event[0], $event[1])" />
    </figure>
  `,
})
export class LineChart {
  readonly title = input.required<string>();
  readonly unit = input.required<string>();
  readonly points = input<ChartPoint[]>([]);
  readonly series = input<ChartSeries[]>([]);
  readonly refs = input<ChartRef[]>([]);
  readonly marks = input<ChartMark[]>([]);
  /** Without one the chart zooms alone. */
  readonly link = input<ChartLink>(new ChartLink());

  protected readonly left = LEFT;
  protected readonly plotHeight = PLOT_HEIGHT;
  protected readonly clipId = `chart-clip-${charts++}`;

  private readonly box = viewChild.required<ElementRef<HTMLElement>>('box');
  private readonly destroyRef = inject(DestroyRef);
  protected readonly width = signal(640);
  /** The stretch being dragged over. */
  protected readonly selection = signal<Range | null>(null);
  /** Set while the button is held. */
  private pressed: { x: number; t: number } | null = null;
  /** Double presses are counted here: browsers don't report a double-click reliably on an element that captures the pointer, nor a double tap at all. */
  private lastPress = { x: 0, at: 0 };

  protected readonly allSeries = computed<ChartSeries[]>(() => (this.series().length ? this.series() : [{ label: this.title(), points: this.points() }]));
  protected readonly multi = computed(() => this.series().length > 0);
  protected readonly right = computed(() => (this.multi() ? 86 : 14));
  protected readonly top = computed(() => (this.marks().length ? TOP_WITH_MARKS : TOP));
  protected readonly height = computed(() => this.top() + PLOT_HEIGHT + AXIS);
  protected readonly plotBottom = computed(() => this.top() + PLOT_HEIGHT);
  protected readonly plotRight = computed(() => this.width() - this.right());
  protected readonly plotWidth = computed(() => Math.max(1, this.plotRight() - LEFT));
  protected readonly frame = computed(() => `M${LEFT} ${this.top()}V${this.plotBottom()}H${this.plotRight()}`);

  protected readonly xWhole = computed<Range>(() => {
    let min = Infinity;
    let max = -Infinity;
    for (const s of this.allSeries()) {
      if (!s.points.length) continue;
      min = Math.min(min, s.points[0].t);
      max = Math.max(max, s.points[s.points.length - 1].t);
    }
    return min < max ? [min, max] : [0, 1];
  });

  /** The link's stretch where it lies inside this chart's readings, else all of it. */
  protected readonly xWindow = computed<Range>(() => {
    const whole = this.xWhole();
    const asked = this.link().window();
    if (!asked || asked[1] <= whole[0] || asked[0] >= whole[1]) return whole;
    return fitWindow(whole, Math.max(asked[0], whole[0]), Math.min(asked[1], whole[1])) ?? whole;
  });
  protected readonly zoomed = computed(() => this.xWindow() !== this.xWhole());

  private readonly shown = computed(() => this.allSeries().map((s) => within(s.points, this.xWindow())));

  /** Always keeps the reference lines in view. */
  private readonly yAxis = computed(() => {
    const [from, to] = this.xWindow();
    const values = [...this.refs().map((r) => r.value)];
    for (const points of this.shown()) for (const p of points) if (p.t >= from && p.t <= to) values.push(p.v);
    return valueAxis(values, 5);
  });

  private readonly xStep = computed(() => timeStep(this.xWindow()[1] - this.xWindow()[0], Math.max(3, Math.floor(this.plotWidth() / 90))));
  /** Past a minute the time axis reads as a clock. */
  private readonly clock = computed(() => this.xWhole()[1] >= 60);
  protected readonly yTicks = computed(() => ticks(this.yAxis().domain, this.yAxis().step));
  protected readonly xTicks = computed(() => ticks(this.xWindow(), this.xStep()));

  protected readonly paths = computed(() =>
    this.shown().map((points) => points.map((p, i) => `${i ? 'L' : 'M'}${this.sx(p.t).toFixed(1)} ${this.sy(p.v).toFixed(1)}`).join('')),
  );

  /** Each mark keeps its row whatever the zoom, and one near the right edge is written to its left. */
  protected readonly shownMarks = computed(() => {
    const [from, to] = this.xWindow();
    return this.marks()
      .map((m, i) => ({ ...m, x: this.sx(m.t), y: 26 - (i % 2) * 14 }))
      .filter((m) => m.t >= from && m.t <= to)
      .map((m) => ({ ...m, flip: m.x > this.plotRight() - 110 }));
  });

  /** Each is labeled above itself, or below where the label would sit on the one above. */
  protected readonly refLines = computed(() => {
    const lines = this.refs().map((r) => ({ label: r.label, y: this.sy(r.value), labelY: this.sy(r.value) - 5 })).sort((a, b) => a.y - b.y);
    for (let i = 1; i < lines.length; i++) if (lines[i].labelY - lines[i - 1].labelY < LABEL_GAP) lines[i].labelY = lines[i].y + 14;
    return lines;
  });

  /** Nudged apart so they never overlap. */
  protected readonly endLabels = computed(() => {
    const labels = this.allSeries()
      .flatMap((s, i) => {
        const points = this.shown()[i];
        return points.length ? [{ label: s.label, y: Math.min(this.plotBottom(), Math.max(this.top(), this.sy(points[points.length - 1].v))) + 4 }] : [];
      })
      .sort((a, b) => a.y - b.y);
    for (let i = 1; i < labels.length; i++) labels[i].y = Math.max(labels[i].y, labels[i - 1].y + LABEL_GAP);
    return labels;
  });

  /** The pointer may be on a linked chart. */
  protected readonly hoverRows = computed(() => {
    const t = this.link().hoverT();
    const [from, to] = this.xWindow();
    if (t === null || t < from || t > to) return null;
    const rows = this.allSeries().flatMap((s, index) => {
      const point = nearest(this.shown()[index], t);
      return point && point.t >= from && point.t <= to ? [{ label: s.label, index, point }] : [];
    });
    return rows.length ? rows : null;
  });

  /** A chart of several recordings has none: one figure for all would say nothing. */
  protected readonly stats = computed(() => {
    if (this.multi()) return null;
    const [from, to] = this.xWindow();
    const values = this.shown()[0].filter((p) => p.t >= from && p.t <= to).map((p) => p.v);
    if (!values.length) return null;
    let min = values[0];
    let max = values[0];
    let sum = 0;
    for (const v of values) {
      min = Math.min(min, v);
      max = Math.max(max, v);
      sum += v;
    }
    return { min, max, mean: sum / values.length };
  });

  protected readonly summary = computed(() => {
    const s = this.stats();
    const range = s ? `: from ${this.value(s.min)} to ${this.value(s.max)} ${this.unit()}` : '';
    return `${this.title()}${range}. Drag across the chart to zoom in, double-click to zoom out.`;
  });

  constructor() {
    afterNextRender(() => {
      const element = this.box().nativeElement;
      const observer = new ResizeObserver(() => this.width.set(Math.max(280, element.clientWidth)));
      observer.observe(element);
      this.destroyRef.onDestroy(() => observer.disconnect());
    });
  }

  protected color(index: number): string {
    return this.multi() ? COLORS[index % COLORS.length] : SINGLE_COLOR;
  }

  protected sx(t: number): number {
    const [a, b] = this.xWindow();
    return LEFT + ((t - a) / (b - a || 1)) * this.plotWidth();
  }

  protected sy(v: number): number {
    const [a, b] = this.yAxis().domain;
    return this.plotBottom() - ((v - a) / (b - a || 1)) * PLOT_HEIGHT;
  }

  protected tick(v: number): string {
    return formatValue(v, decimalsOf(this.yAxis().step));
  }

  /** One decimal finer than the axis counts in. */
  protected value(v: number): string {
    return formatValue(v, decimalsOf(this.yAxis().step) + 1);
  }

  protected axisTime(t: number): string {
    return formatTime(t, this.xStep(), this.clock());
  }

  /** To the tenth of a second. */
  protected time(t: number): string {
    return formatTime(t, 0.1, this.clock());
  }

  /** Right of the crosshair, or left of it in the right half of the plot, so the readout never leaves the chart. */
  protected tipLeft(t: number): number | null {
    return this.onRightHalf(t) ? null : this.sx(t) + 12;
  }

  protected tipRight(t: number): number | null {
    return this.onRightHalf(t) ? this.width() - this.sx(t) + 12 : null;
  }

  private onRightHalf(t: number): boolean {
    return this.sx(t) > LEFT + this.plotWidth() / 2;
  }

  /** Zooms this chart and every chart linked to it. */
  protected show(from: number, to: number): void {
    this.link().window.set(fitWindow(this.xWhole(), from, to));
  }

  protected reset(): void {
    this.link().window.set(null);
  }

  private timeAt(clientX: number): number {
    const [a, b] = this.xWindow();
    const ratio = (clientX - this.box().nativeElement.getBoundingClientRect().left - LEFT) / this.plotWidth();
    return a + Math.min(1, Math.max(0, ratio)) * (b - a);
  }

  protected press(event: PointerEvent): void {
    if (event.button !== 0) return;
    // Captured, so a drag that leaves the chart still ends here.
    this.box().nativeElement.setPointerCapture?.(event.pointerId);
    this.pressed = { x: event.clientX, t: this.timeAt(event.clientX) };

    const double = event.timeStamp - this.lastPress.at < DOUBLE_MS && Math.abs(event.clientX - this.lastPress.x) < DRAG_PX;
    this.lastPress = { x: event.clientX, at: double ? 0 : event.timeStamp };
    if (double) this.reset();
  }

  protected move(event: PointerEvent): void {
    const t = this.timeAt(event.clientX);
    this.link().hoverT.set(t);
    const from = this.pressed;
    this.selection.set(from && Math.abs(event.clientX - from.x) >= DRAG_PX ? [Math.min(from.t, t), Math.max(from.t, t)] : null);
  }

  protected release(): void {
    const selected = this.selection();
    this.cancel();
    if (selected) this.show(selected[0], selected[1]);
  }

  protected cancel(): void {
    this.pressed = null;
    this.selection.set(null);
  }

  protected leave(): void {
    if (!this.pressed) this.link().hoverT.set(null);
  }

  /** With Ctrl held the wheel zooms about the pointer. Sideways, or with Shift, it moves along a zoomed chart. Otherwise the page scrolls. */
  protected wheel(event: WheelEvent): void {
    const [a, b] = this.xWindow();
    if (event.ctrlKey || event.metaKey) {
      const at = this.timeAt(event.clientX);
      const factor = Math.exp(event.deltaY * 0.002);
      this.show(at - (at - a) * factor, at + (b - at) * factor);
    } else if (this.zoomed() && (event.shiftKey || Math.abs(event.deltaX) > Math.abs(event.deltaY))) {
      const shift = ((event.deltaX || event.deltaY) / this.plotWidth()) * (b - a);
      this.show(a + shift, b + shift);
    } else {
      return;
    }
    event.preventDefault();
  }

  protected key(event: KeyboardEvent): void {
    const [a, b] = this.xWindow();
    const quarter = (b - a) / 4;
    const moves: Record<string, Range> = {
      '+': [a + quarter, b - quarter],
      '=': [a + quarter, b - quarter],
      '-': [a - quarter * 2, b + quarter * 2],
      ArrowLeft: [a - quarter, b - quarter],
      ArrowRight: [a + quarter, b + quarter],
    };
    const move = moves[event.key];
    if (move) this.show(move[0], move[1]);
    else if (event.key === 'Escape' && this.zoomed()) this.reset();
    else return;
    event.preventDefault();
  }
}
