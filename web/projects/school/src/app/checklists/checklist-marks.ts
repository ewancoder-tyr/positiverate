import { Injectable, signal } from '@angular/core';

const STORAGE_KEY = 'checklists.marks.v1';

/**
 * Marked checklist lines, kept in browser storage. A line's key starts with the keys of its checklist and its list,
 * so a list or a whole checklist is cleared by prefix.
 */
@Injectable({ providedIn: 'root' })
export class ChecklistMarks {
  private readonly marked = signal<ReadonlySet<string>>(read());

  has(key: string): boolean {
    return this.marked().has(key);
  }

  toggle(key: string): void {
    const next = new Set(this.marked());
    if (!next.delete(key)) next.add(key);
    this.keep(next);
  }

  clear(prefix: string): void {
    this.keep(new Set([...this.marked()].filter((key) => !key.startsWith(prefix))));
  }

  private keep(next: ReadonlySet<string>): void {
    this.marked.set(next);
    try {
      localStorage.setItem(STORAGE_KEY, JSON.stringify([...next]));
    } catch {
      // Storage is off or full: the marks still hold until the page is closed.
    }
  }
}

function read(): ReadonlySet<string> {
  try {
    const stored: unknown = JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '[]');
    return new Set(Array.isArray(stored) ? stored.filter((key) => typeof key === 'string') : []);
  } catch {
    return new Set();
  }
}
