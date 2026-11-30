import { OwnTerrain } from './replay-host';

/** The public terrain tiles on AWS (Tilezen), in the OpenStreetMap tile grid and the Terrarium format. Used where the host has no heights. */
export const ELEVATION_URL = 'https://s3.amazonaws.com/elevation-tiles-prod/terrarium';
export const ELEVATION_CREDIT_URL = 'https://github.com/tilezen/joerd/blob/master/docs/attribution.md';
/** The finest zoom the terrain tiles have. A finer map tile takes its heights from the part of its parent it covers. */
const MAX_ZOOM = 15;
const SIZE = 256;
const MAX_CACHED = 300;

/** Terrarium packs meters into the colors: red × 256 + green + blue / 256 − 32768. */
export function decodeTerrarium(rgba: Uint8ClampedArray): Float32Array {
  const heights = new Float32Array(rgba.length / 4);
  for (let i = 0; i < heights.length; i++) heights[i] = rgba[i * 4] * 256 + rgba[i * 4 + 1] + rgba[i * 4 + 2] / 256 - 32768;
  return heights;
}

/**
 * Heights on a (segments + 1)² grid over part of a square height image, north row first, read between pixels.
 * The part is the tile (offsetX, offsetY) of a `split` × `split` division of the image.
 */
export function sampleGrid(heights: Float32Array, size: number, split: number, offsetX: number, offsetY: number, segments: number): Float32Array {
  const out = new Float32Array((segments + 1) ** 2);
  for (let row = 0; row <= segments; row++) {
    for (let col = 0; col <= segments; col++) {
      out[row * (segments + 1) + col] = samplePoint(heights, size, (offsetX + col / segments) / split, (offsetY + row / segments) / split);
    }
  }
  return out;
}

/** The height at a point of a square height image, given from 0 to 1 across (west to east) and down (north to south). */
export function samplePoint(heights: Float32Array, size: number, across: number, down: number): number {
  const at = (px: number, py: number) => heights[Math.min(size - 1, py) * size + Math.min(size - 1, px)];
  const x = across * (size - 1);
  const y = down * (size - 1);
  const x0 = Math.floor(x);
  const y0 = Math.floor(y);
  const fx = x - x0;
  const fy = y - y0;
  const top = at(x0, y0) * (1 - fx) + at(x0 + 1, y0) * fx;
  const bottom = at(x0, y0 + 1) * (1 - fx) + at(x0 + 1, y0 + 1) * fx;
  return top * (1 - fy) + bottom * fy;
}

/** 'sim' is the host's own tiles. */
export type ElevationSource = 'sim' | 'online';

export class ElevationTiles {
  private readonly cache = new Map<string, Promise<Float32Array | null>>();

  /** Called for each tile that arrives, so the online sources are credited only when they were used. */
  constructor(
    private readonly onSource: (source: ElevationSource) => void = () => undefined,
    private readonly own?: OwnTerrain,
  ) {}

  /** Meters above sea level over map tile z/x/y, north row first. */
  async grid(z: number, x: number, y: number, segments: number): Promise<Float32Array | null> {
    const shift = Math.max(0, z - MAX_ZOOM);
    const split = 2 ** shift;
    const parentX = Math.floor(x / split);
    const parentY = Math.floor(y / split);
    const heights = await this.tile(z - shift, parentX, parentY);
    return heights && sampleGrid(heights, SIZE, split, x - parentX * split, y - parentY * split, segments);
  }

  /** Meters above sea level, from the finest tiles. */
  async heightAt(latDeg: number, lonDeg: number): Promise<number | null> {
    const count = 2 ** MAX_ZOOM;
    const fx = ((lonDeg + 180) / 360) * count;
    const fy = ((1 - Math.asinh(Math.tan((latDeg * Math.PI) / 180)) / Math.PI) / 2) * count;
    const heights = await this.tile(MAX_ZOOM, Math.floor(fx), Math.floor(fy));
    return heights && samplePoint(heights, SIZE, fx - Math.floor(fx), fy - Math.floor(fy));
  }

  private tile(z: number, x: number, y: number): Promise<Float32Array | null> {
    const count = 2 ** z;
    const column = ((x % count) + count) % count;
    const key = `${z}/${column}/${y}`;
    let pending = this.cache.get(key);
    if (!pending) {
      pending = this.fetchEither(z, column, y);
      this.cache.set(key, pending);
      // A Map keeps insertion order, so the oldest goes first.
      if (this.cache.size > MAX_CACHED) this.cache.delete(this.cache.keys().next().value!);
    }
    return pending;
  }

  private async fetchEither(z: number, x: number, y: number): Promise<Float32Array | null> {
    const fromSim = this.own ? await fetchHeights(this.own.tileUrl(z, x, y)) : null;
    if (fromSim) {
      this.onSource('sim');
      return fromSim;
    }
    const online = await fetchHeights(`${ELEVATION_URL}/${z}/${x}/${y}.png`);
    if (online) this.onSource('online');
    return online;
  }
}

/** Null when there is no tile (a host answers 204 for one it can't make) or the fetch fails. */
async function fetchHeights(url: string): Promise<Float32Array | null> {
  try {
    const response = await fetch(url);
    if (response.status !== 200) return null;
    // No color management: the colors are numbers, and any conversion would change the heights.
    const image = await createImageBitmap(await response.blob(), { colorSpaceConversion: 'none', premultiplyAlpha: 'none' });
    const canvas = document.createElement('canvas');
    canvas.width = canvas.height = SIZE;
    const context = canvas.getContext('2d', { willReadFrequently: true })!;
    context.drawImage(image, 0, 0, SIZE, SIZE);
    image.close();
    return decodeTerrarium(context.getImageData(0, 0, SIZE, SIZE).data);
  } catch {
    return null;
  }
}
