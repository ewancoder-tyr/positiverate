export interface ReplaySources {
  /**
   * A binary glTF whose moving parts name their hinges, as `dev/model/c172p-to-glb.mjs` writes it
   * (the file is in this library's `public/models/c172p`). Without one a plain stand-in is drawn and nothing moves.
   */
  aircraftModel?: string;
  /** Asked before the public tiles. */
  terrain?: OwnTerrain;
}

/**
 * Ground heights in the map's tile grid and the Terrarium format (a 256 × 256 PNG, meters as
 * red × 256 + green + blue / 256 − 32768). Any answer other than 200 means there is no tile there,
 * and the public one is fetched instead.
 */
export interface OwnTerrain {
  tileUrl(z: number, x: number, y: number): string;
  /** Shown under the picture after "Elevation: " when such a tile was used. */
  credit: string;
}

/** The viewer's choices, kept between visits. Every key begins with `replay.`. */
export interface ReplayPreferences {
  flag(key: string, fallback: boolean): boolean;
  /** Clamped to min and max. */
  number(key: string, fallback: number, min: number, max: number): number;
  text(key: string): string | null;
  save(key: string, value: boolean | number | string): void;
}

/** Lasts as long as the page, for a host that gives the replay nowhere to keep choices. */
export class PassingPreferences implements ReplayPreferences {
  private readonly kept = new Map<string, string>();

  flag(key: string, fallback: boolean): boolean {
    const stored = this.kept.get(key);
    return stored === undefined ? fallback : stored === 'true';
  }

  number(key: string, fallback: number, min: number, max: number): number {
    const value = this.kept.has(key) ? Number(this.kept.get(key)) : NaN;
    return Number.isFinite(value) ? Math.min(max, Math.max(min, value)) : fallback;
  }

  text(key: string): string | null {
    return this.kept.get(key) ?? null;
  }

  save(key: string, value: boolean | number | string): void {
    this.kept.set(key, String(value));
  }
}
