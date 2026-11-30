import { describe, expect, it } from 'vitest';
import { cloudLayers, windComponents, windFrom } from './weather';

describe('weather', () => {
  it('reads X-Plane\'s wind vector as where the air goes, and gives where it comes from', () => {
    // Air moving north (Z is south) is a south wind.
    expect(windFrom(0, -10)).toEqual({ fromDeg: 180, kt: expect.closeTo(19.4, 1) });
    // Air moving east is a west wind.
    expect(windFrom(10, 0)?.fromDeg).toBe(270);
    // Air moving south is a north wind, written 360 as in a METAR.
    expect(windFrom(0, 10)?.fromDeg).toBe(360);
    expect(windFrom(0.1, 0.1)).toEqual({ fromDeg: 0, kt: 0 });
    expect(windFrom(undefined, 1)).toBeNull();
  });

  it('splits the wind into headwind and crosswind for the heading flown', () => {
    const wind = { fromDeg: 300, kt: 20 };
    const heading270 = windComponents(wind, 270);
    expect(heading270.headwind).toBeCloseTo(17.3, 1);
    expect(heading270.crosswind).toBeCloseTo(10, 1);

    const tail = windComponents(wind, 120);
    expect(tail.headwind).toBeCloseTo(-20, 1);
    expect(windComponents(wind, 30).crosswind).toBeCloseTo(-20, 1);
  });

  it('turns cloud cover into METAR layers, lowest first, leaving out what is less than an eighth', () => {
    expect(
      cloudLayers([
        { cover: 0.7, baseFtMsl: 9000 },
        { cover: 0.3, baseFtMsl: 3500 },
        { cover: 0.05, baseFtMsl: 1200 },
        { cover: 1, baseFtMsl: 20000 },
      ]),
    ).toEqual([
      { cover: 'FEW', baseFtMsl: 3500 },
      { cover: 'BKN', baseFtMsl: 9000 },
      { cover: 'OVC', baseFtMsl: 20000 },
    ]);
  });
});
