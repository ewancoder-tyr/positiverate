import { fitWindow, formatTime, nearest, niceStep, ticks, timeStep, valueAxis, within } from './chart-scale';

const points = [0, 1, 2, 3, 4, 5].map((t) => ({ t, v: t * 10 }));

describe('chart scale', () => {
  it('counts in steps of 1, 2, and 5', () => {
    expect(niceStep(100, 5)).toBe(20);
    expect(niceStep(0.9, 5)).toBe(0.2);
    expect(niceStep(2300, 5)).toBe(500);
  });

  it('counts time as a clock does', () => {
    expect(timeStep(40, 8)).toBe(5);
    expect(timeStep(300, 8)).toBe(60);
    expect(timeStep(2, 8)).toBe(0.5);
  });

  it('writes ticks without rounding noise', () => {
    expect(ticks([0, 0.6], 0.2)).toEqual([0, 0.2, 0.4, 0.6]);
    expect(ticks([98, 101], 1)).toEqual([98, 99, 100, 101]);
  });

  it('begins and ends the value axis on a step', () => {
    expect(valueAxis([98.2, 100.6], 5)).toEqual({ domain: [98, 101], step: 0.5 });
    expect(valueAxis([-40, 180], 5)).toEqual({ domain: [-50, 200], step: 50 });
  });

  it('gives a flat line room sized to its values', () => {
    expect(valueAxis([0, 0], 5).domain).toEqual([-1, 1]);
    const ratio = valueAxis([0.27, 0.27], 5).domain;
    expect(ratio[0]).toBeGreaterThan(0.2);
    expect(ratio[1]).toBeLessThan(0.35);
    expect(valueAxis([], 5).domain).toEqual([0, 1]);
  });

  it('writes time in seconds, or as a clock past a minute', () => {
    expect(formatTime(12, 5, false)).toBe('12s');
    expect(formatTime(12.5, 0.5, false)).toBe('12.5s');
    expect(formatTime(65, 5, true)).toBe('1:05');
    expect(formatTime(65.25, 0.1, true)).toBe('1:05.3');
    expect(formatTime(59.97, 0.1, true)).toBe('1:00.0');
  });

  it('keeps the points on show and one neighbor each side', () => {
    expect(within(points, [1.5, 3.5]).map((p) => p.t)).toEqual([1, 2, 3, 4]);
    expect(within(points, [0, 5])).toHaveLength(6);
  });

  it('finds the reading nearest a moment', () => {
    expect(nearest(points, 2.4)?.t).toBe(2);
    expect(nearest(points, 2.6)?.t).toBe(3);
    expect(nearest(points, -3)?.t).toBe(0);
    expect(nearest(points, 99)?.t).toBe(5);
    expect(nearest([], 1)).toBeUndefined();
  });

  it('fits a zoomed stretch inside the whole', () => {
    expect(fitWindow([0, 40], 30, 10)).toEqual([10, 30]);
    expect(fitWindow([0, 40], -5, 10)).toEqual([0, 15]);
    expect(fitWindow([0, 40], 35, 50)).toEqual([25, 40]);
    expect(fitWindow([0, 40], 20, 20.2)).toEqual([19.6, 20.6]);
  });

  it('calls a stretch that covers everything not zoomed', () => {
    expect(fitWindow([0, 40], 0, 40)).toBeNull();
    expect(fitWindow([0, 40], -10, 90)).toBeNull();
  });
});
