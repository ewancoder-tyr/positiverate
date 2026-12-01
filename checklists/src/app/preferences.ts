import { Injectable, signal } from '@angular/core';
import { Aircraft } from './library';

const STORAGE_KEY = 'checklists.preferences.v1';

interface Stored {
  /** The chosen variant of each aircraft, by aircraft id. */
  variants: Record<string, string>;
  details: boolean;
}

/** This device's choices, kept in browser storage. */
@Injectable({ providedIn: 'root' })
export class Preferences {
  private readonly stored = signal<Stored>(read());

  readonly details = () => this.stored().details;

  /** The variant to show: the chosen one while the aircraft still has it, else its first. */
  variant(aircraft: Aircraft): string | undefined {
    const chosen = this.stored().variants[aircraft.id];
    return aircraft.variants?.find((variant) => variant.id === chosen)?.id ?? aircraft.variants?.[0]?.id;
  }

  chooseVariant(aircraft: string, variant: string): void {
    this.keep({ ...this.stored(), variants: { ...this.stored().variants, [aircraft]: variant } });
  }

  setDetails(details: boolean): void {
    this.keep({ ...this.stored(), details });
  }

  private keep(next: Stored): void {
    this.stored.set(next);
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(next));
    } catch {
      // Storage is off or full: the choices still hold until the app is closed.
    }
  }
}

function read(): Stored {
  try {
    const stored = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '{}') as Partial<Stored> | null;
    const variants = Object.entries(stored?.variants ?? {}).filter(([, variant]) => typeof variant === 'string');
    return { variants: Object.fromEntries(variants), details: stored?.details === true };
  } catch {
    return { variants: {}, details: false };
  }
}
