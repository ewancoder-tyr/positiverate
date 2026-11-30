const KT_PER_MS = 1.943844;
const FPM_PER_MS = 196.8504;
const INHG_PER_HPA = 0.02953;
const CALM_KT = 1;

export interface Wind {
  /** Degrees true, the direction it blows from, as in a METAR. */
  fromDeg: number;
  kt: number;
}

/**
 * X-Plane gives the air's velocity, X east and Z south: the direction the wind blows to.
 * Checked on a recording: read this way, the heading matches the ground track within a degree.
 */
export function windFrom(eastMs: number | null | undefined, southMs: number | null | undefined): Wind | null {
  if (eastMs === null || eastMs === undefined || southMs === null || southMs === undefined) return null;
  const kt = Math.hypot(eastMs, southMs) * KT_PER_MS;
  if (kt < CALM_KT) return { fromDeg: 0, kt: 0 };
  const towardDeg = (Math.atan2(eastMs, -southMs) * 180) / Math.PI;
  return { fromDeg: Math.round((towardDeg + 180 + 360) % 360) || 360, kt };
}

/** Positive headwind is on the nose, positive crosswind comes from the right. */
export function windComponents(wind: Wind, headingDeg: number): { headwind: number; crosswind: number } {
  const angle = ((wind.fromDeg - headingDeg) * Math.PI) / 180;
  return { headwind: wind.kt * Math.cos(angle), crosswind: wind.kt * Math.sin(angle) };
}

export const verticalAirFpm = (upMs: number): number => upMs * FPM_PER_MS;
export const inchesOfMercury = (hpa: number): number => hpa * INHG_PER_HPA;

export type CloudCover = 'FEW' | 'SCT' | 'BKN' | 'OVC';
export interface CloudLayer {
  cover: CloudCover;
  baseFtMsl: number;
}

/**
 * Lowest first, in eighths of the sky (FEW 1–2, SCT 3–4, BKN 5–7, OVC 8).
 * Takes the cover as 0 to 1, which is not confirmed: no recording had more than 0.055.
 */
export function cloudLayers(layers: { cover?: number | null; baseFtMsl?: number | null }[]): CloudLayer[] {
  const out: CloudLayer[] = [];
  for (const layer of layers) {
    const oktas = Math.round((layer.cover ?? 0) * 8);
    if (oktas < 1 || layer.baseFtMsl === null || layer.baseFtMsl === undefined) continue;
    const cover: CloudCover = oktas <= 2 ? 'FEW' : oktas <= 4 ? 'SCT' : oktas < 8 ? 'BKN' : 'OVC';
    out.push({ cover, baseFtMsl: layer.baseFtMsl });
  }
  return out.sort((a, b) => a.baseFtMsl - b.baseFtMsl);
}
