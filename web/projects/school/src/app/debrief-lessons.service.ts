import { Injectable } from '@angular/core';

const KEY = 'positiverate.debrief.lessons';

/**
 * Which lesson each recording belongs to, as far as this tab has seen. A debrief learns it only from the recording,
 * which takes a moment to arrive, and the lesson's trail and tabs must be on the page before that.
 * Kept in sessionStorage so a reloaded debrief keeps its navigation. Losing it costs only that moment.
 */
@Injectable({ providedIn: 'root' })
export class DebriefLessons {
  private readonly known = new Map<string, string>(read());

  of(attemptId: string): string | undefined {
    return this.known.get(attemptId);
  }

  remember(attemptId: string, exerciseId: string): void {
    if (this.known.get(attemptId) === exerciseId) return;
    this.known.set(attemptId, exerciseId);
    try {
      sessionStorage.setItem(KEY, JSON.stringify([...this.known].slice(-200)));
    } catch {
      // Without storage it is remembered until the page is reloaded.
    }
  }
}

function read(): [string, string][] {
  try {
    return JSON.parse(sessionStorage.getItem(KEY) ?? '[]') as [string, string][];
  } catch {
    return [];
  }
}
