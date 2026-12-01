import { Injectable, signal } from '@angular/core';
import { Checklist } from '../../checklist';
import { LIBRARY } from '../library';
import { fingerprint, read, same } from './tidy';

const STORAGE_KEY = 'checklists.edits.v1';

interface Copy {
  checklist: Checklist;
  /** The fingerprint of the checklist the app came with when the edit began. */
  base: string;
}

type Copies = Readonly<Record<string, Copy>>;

/**
 * The pilot's own wording of the checklists, kept on this device and shown in place of what the app came with.
 * A copy is a whole checklist under `<aircraft>/<checklist>`. Everything that stores them is here, so syncing
 * them between devices later is a change to this class alone.
 */
@Injectable({ providedIn: 'root' })
export class Edits {
  private readonly copies = signal<Copies>(stored());

  constructor() {
    // What was dropped while reading must not wait in storage for the next edit.
    this.store(this.copies());
  }

  /** The checklist to show: the pilot's copy while it differs from the one the app came with. */
  of(aircraft: string, builtIn: Checklist): Checklist {
    return this.copy(aircraft, builtIn)?.checklist ?? builtIn;
  }

  edited(aircraft: string, builtIn: Checklist): boolean {
    return this.copy(aircraft, builtIn) !== undefined;
  }

  /** True when the app's own checklist was changed, by an update, after this copy was begun. */
  outdated(aircraft: string, builtIn: Checklist): boolean {
    const copy = this.copy(aircraft, builtIn);
    return copy !== undefined && copy.base !== fingerprint(builtIn);
  }

  keep(aircraft: string, builtIn: Checklist, checklist: Checklist): void {
    const base = this.copy(aircraft, builtIn)?.base ?? fingerprint(builtIn);
    this.store({ ...this.copies(), [`${aircraft}/${builtIn.id}`]: { checklist, base } });
  }

  reset(aircraft: string, checklist: string): void {
    const key = `${aircraft}/${checklist}`;
    this.store(Object.fromEntries(Object.entries(this.copies()).filter(([one]) => one !== key)));
  }

  private copy(aircraft: string, builtIn: Checklist): Copy | undefined {
    const copy = this.copies()[`${aircraft}/${builtIn.id}`];
    return copy && !same(copy.checklist, builtIn) ? copy : undefined;
  }

  private store(next: Copies): void {
    this.copies.set(next);
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify(next));
    } catch {
      // Storage is off or full: the edits still hold until the app is closed.
    }
  }
}

/**
 * A copy that reads as the app's own checklist now does is dropped: the edit became the default, and must not
 * come back as an edit when the default changes again.
 */
function stored(): Copies {
  try {
    const all: unknown = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '{}');
    const copies: Record<string, Copy> = {};
    for (const aircraft of LIBRARY) {
      for (const builtIn of aircraft.checklists) {
        const key = `${aircraft.id}/${builtIn.id}`;
        const copy = (all as Record<string, Partial<Copy> | undefined> | null)?.[key];
        const checklist = read(copy?.checklist);
        if (checklist && !same(checklist, builtIn)) {
          copies[key] = { checklist: { ...checklist, id: builtIn.id }, base: String(copy?.base) };
        }
      }
    }
    return copies;
  } catch {
    return {};
  }
}
