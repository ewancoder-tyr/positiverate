import { Injectable } from '@angular/core';

const PREFIX = 'positiverate.';

/**
 * Small preferences kept in this browser: voice, volume, replay options. Reading and writing never throw:
 * where the browser refuses storage, a setting lasts for the visit.
 */
@Injectable({ providedIn: 'root' })
export class SettingsService {
  private readonly session = new Map<string, string>();

  flag(key: string, fallback: boolean): boolean {
    const stored = this.read(key);
    return stored === null ? fallback : stored === 'true';
  }

  /** Clamped to min and max. The fallback when nothing valid is stored. */
  number(key: string, fallback: number, min: number, max: number): number {
    const stored = this.read(key);
    const value = stored === null ? NaN : Number(stored);
    return Number.isFinite(value) ? Math.min(max, Math.max(min, value)) : fallback;
  }

  text(key: string): string | null {
    return this.read(key);
  }

  save(key: string, value: boolean | number | string): void {
    this.session.set(key, String(value));
    try {
      localStorage.setItem(PREFIX + key, String(value));
    } catch {
      // Kept for this visit only.
    }
  }

  clearAll(): void {
    this.session.clear();
    try {
      Object.keys(localStorage).filter((k) => k.startsWith(PREFIX)).forEach((k) => localStorage.removeItem(k));
    } catch {
      // Nothing was stored.
    }
  }

  private read(key: string): string | null {
    if (this.session.has(key)) return this.session.get(key)!;
    try {
      return localStorage.getItem(PREFIX + key);
    } catch {
      return null;
    }
  }
}
