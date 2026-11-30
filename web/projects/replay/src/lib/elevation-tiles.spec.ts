import { afterEach, describe, expect, it, vi } from 'vitest';
import { ElevationTiles, decodeTerrarium, sampleGrid, samplePoint } from './elevation-tiles';

describe('elevation tiles', () => {
  it('decodes Terrarium colors into meters', () => {
    // 32768 + 1234.5 = 34002.5 = 132 × 256 + 210 + 128 / 256
    const rgba = new Uint8ClampedArray([128, 0, 0, 255, 132, 210, 128, 255]);
    expect([...decodeTerrarium(rgba)]).toEqual([0, 1234.5]);
  });

  it('samples a grid between pixels, north row first', () => {
    // A 2 × 2 image rising to the east: 0 m on the west column, 100 m on the east.
    const heights = new Float32Array([0, 100, 0, 100]);
    const grid = sampleGrid(heights, 2, 1, 0, 0, 2);
    expect([...grid]).toEqual([0, 50, 100, 0, 50, 100, 0, 50, 100]);
  });

  it('takes a finer tile from the part of its parent it covers', () => {
    // A 3 × 3 image rising to the south, split in two: the bottom-right quarter covers rows 1 to 2.
    const heights = new Float32Array([0, 0, 0, 10, 10, 10, 20, 20, 20]);
    const grid = sampleGrid(heights, 3, 2, 1, 1, 1);
    expect([...grid]).toEqual([10, 10, 20, 20]);
  });

  it('reads one point between pixels', () => {
    const heights = new Float32Array([0, 100, 0, 100]);
    expect(samplePoint(heights, 2, 0.25, 0.5)).toBe(25);
  });
});

describe('where the heights are asked for', () => {
  afterEach(() => vi.unstubAllGlobals());

  /** Every address answers 204, "none here", and is written down. */
  function nothingAnywhere(): string[] {
    const asked: string[] = [];
    vi.stubGlobal('fetch', (url: string) => {
      asked.push(url);
      return Promise.resolve({ status: 204 });
    });
    return asked;
  }

  it('asks the host\u2019s own tile first, and the public one where the host has none', async () => {
    const asked = nothingAnywhere();
    const tiles = new ElevationTiles(undefined, { tileUrl: (z, x, y) => `api/terrain/${z}/${x}/${y}.png`, credit: 'X-Plane' });
    expect(await tiles.grid(10, 163, 395, 4)).toBeNull();
    expect(asked).toEqual(['api/terrain/10/163/395.png', 'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/10/163/395.png']);
  });

  it('asks only the public one for a host with no heights of its own, and each tile once', async () => {
    const asked = nothingAnywhere();
    const tiles = new ElevationTiles();
    await tiles.grid(10, 163, 395, 4);
    await tiles.grid(10, 163, 395, 4);
    // A map tile finer than the terrain has takes its part of the zoom 15 tile above it.
    await tiles.grid(16, 2, 3, 4);
    expect(asked).toEqual(['https://s3.amazonaws.com/elevation-tiles-prod/terrarium/10/163/395.png', 'https://s3.amazonaws.com/elevation-tiles-prod/terrarium/15/1/1.png']);
  });
});
