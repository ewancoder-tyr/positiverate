import { describe, expect, it } from 'vitest';
import { ReplaySample } from './replay-sample';
import { indexAt, lerp, lerpAngle, placeSamples, propellerAngles } from './flight-path';

const at = (simTimeS: number, more: Partial<ReplaySample> = {}): ReplaySample => ({ simTimeS, latitudeDeg: 40, longitudeDeg: -100, altitudeFtMsl: 3000, ...more });

describe('flight path', () => {
  it('lays samples out in meters east and north of the first, above the runway', () => {
    const placed = placeSamples([at(0, { heightAboveRunwayFt: 1000 }), at(1, { latitudeDeg: 40.01, altitudeFtMsl: 3500 })]);

    expect(placed[0]).toEqual({ e: 0, n: 0, h: expect.closeTo(304.8, 1) });
    expect(placed[1].n).toBeCloseTo(1112, 0);
    expect(placed[1].h).toBeCloseTo(457.2, 1);
  });

  it('puts the ground a little below the lowest point when the recording has no height', () => {
    const placed = placeSamples([at(0), at(1, { altitudeFtMsl: 2900 })]);

    expect(placed[1].h).toBeCloseTo(30.48, 2);
  });

  it('finds the sample at or before a moment', () => {
    const samples = [at(100), at(100.2), at(100.4)];

    expect(indexAt(samples, 0)).toBe(0);
    expect(indexAt(samples, 0.3)).toBe(1);
    expect(indexAt(samples, 9)).toBe(2);
  });

  it('interpolates readings, and headings the short way through north', () => {
    expect(lerp(10, 20, 0.5)).toBe(15);
    expect(lerp(undefined, 20, 0.5)).toBeUndefined();
    expect(lerp(10, undefined, 0.5)).toBe(10);
    expect(lerpAngle(350, 10, 0.5)).toBe(360);
  });

  it('turns the propeller with the engine, and not at all with it stopped', () => {
    const angles = propellerAngles([at(0, { engineRpm: 600 }), at(1, { engineRpm: 0 }), at(3)]);

    expect(angles[0]).toBe(0);
    expect(angles[1]).toBeCloseTo(2 * Math.PI, 5);
    expect(angles[2]).toBe(angles[1]);
  });
});
