export interface ChartPoint { t: number; v: number; }
export type Range = [number, number];

/** In seconds. */
const TIME_STEPS = [0.1, 0.2, 0.5, 1, 2, 5, 10, 15, 30, 60, 120, 300, 600, 900, 1800, 3600];

/** The shortest stretch to zoom into, in seconds: at ten readings a second less would show a handful of points. */
const SHORTEST_S = 1;

/** The smallest of 1, 2, 5 times a power of ten that divides the span into at most `count` parts. */
export function niceStep(span: number, count: number): number {
  const rough = span / Math.max(1, count);
  if (!(rough > 0)) return 1;
  const power = Math.pow(10, Math.floor(Math.log10(rough)));
  return [1, 2, 5, 10].map((m) => m * power).find((s) => s >= rough * (1 - 1e-9)) ?? rough;
}

/** Whole seconds and minutes, as a clock counts them. */
export function timeStep(span: number, count: number): number {
  const rough = span / Math.max(1, count);
  return TIME_STEPS.find((s) => s >= rough) ?? niceStep(span, count);
}

/** How many decimals a step needs to be written exactly. */
export function decimalsOf(step: number): number {
  return Math.max(0, -Math.floor(Math.log10(step) + 1e-9));
}

export function ticks([min, max]: Range, step: number): number[] {
  const out: number[] = [];
  const decimals = decimalsOf(step);
  for (let i = Math.ceil(min / step - 1e-9); i * step <= max + step * 1e-9; i++) out.push(Number((i * step).toFixed(decimals)));
  return out;
}

/**
 * The range begins and ends on a step, so the frame carries round numbers.
 * A flat line still gets some room, sized to its values: a flap ratio is not padded like an altitude.
 */
export function valueAxis(values: Iterable<number>, count: number): { domain: Range; step: number } {
  let min = Infinity;
  let max = -Infinity;
  for (const v of values) {
    if (v < min) min = v;
    if (v > max) max = v;
  }
  if (min > max) return { domain: [0, 1], step: 0.5 };

  const least = Math.min(1, Math.max(Math.abs(min), Math.abs(max)) * 0.1 || 1);
  if (max - min < least * 2) {
    const middle = (min + max) / 2;
    min = middle - least;
    max = middle + least;
  }
  const step = niceStep(max - min, count);
  const decimals = decimalsOf(step);
  return { domain: [Number((Math.floor(min / step + 1e-9) * step).toFixed(decimals)), Number((Math.ceil(max / step - 1e-9) * step).toFixed(decimals))], step };
}

/** Never "-0". */
export function formatValue(value: number, decimals: number): string {
  const text = value.toFixed(decimals);
  return Number(text) === 0 ? text.replace('-', '') : text;
}

/** "12s" on a short chart, "1:05" once the chart runs past a minute, with tenths where the step asks for them. */
export function formatTime(t: number, step: number, clock: boolean): string {
  const decimals = decimalsOf(step);
  if (!clock) return `${formatValue(t, decimals)}s`;
  const sign = t < 0 ? '-' : '';
  const whole = Math.abs(t);
  const seconds = (whole % 60).toFixed(decimals).padStart(decimals ? decimals + 3 : 2, '0');
  // 59.96 written to one decimal is the next minute, not 0:60.0.
  return Number(seconds) >= 60 ? `${sign}${Math.floor(whole / 60) + 1}:${(0).toFixed(decimals).padStart(decimals ? decimals + 3 : 2, '0')}` : `${sign}${Math.floor(whole / 60)}:${seconds}`;
}

/** Points are in time order. */
function firstAtOrAfter(points: ChartPoint[], t: number): number {
  let low = 0;
  let high = points.length;
  while (low < high) {
    const middle = (low + high) >> 1;
    if (points[middle].t < t) low = middle + 1;
    else high = middle;
  }
  return low;
}

/** Includes one neighbor on each side, so the line runs to the edges. */
export function within(points: ChartPoint[], [from, to]: Range): ChartPoint[] {
  return points.slice(Math.max(0, firstAtOrAfter(points, from) - 1), Math.min(points.length, firstAtOrAfter(points, to) + 1));
}

export function nearest(points: ChartPoint[], t: number): ChartPoint | undefined {
  const after = firstAtOrAfter(points, t);
  const a = points[after - 1];
  const b = points[after];
  if (!a || !b) return a ?? b;
  return t - a.t <= b.t - t ? a : b;
}

/**
 * No shorter than a second, moved back in where it sticks out,
 * and null once it covers everything: the chart is not zoomed.
 */
export function fitWindow(whole: Range, from: number, to: number): Range | null {
  const all = whole[1] - whole[0];
  let span = Math.abs(to - from);
  let start = Math.min(from, to);
  if (all <= SHORTEST_S || span >= all * 0.999) return null;
  if (span < SHORTEST_S) {
    start -= (SHORTEST_S - span) / 2;
    span = SHORTEST_S;
  }
  start = Math.min(Math.max(start, whole[0]), whole[1] - span);
  return [start, start + span];
}
