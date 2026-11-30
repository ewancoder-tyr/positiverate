import { Injectable, inject, signal } from '@angular/core';
import { ApiService } from './api.service';
import { SittingSummary } from './api/contracts';

/** How well each exam was passed, so a list can tell a pass with questions missed from a clean one. */
@Injectable({ providedIn: 'root' })
export class ExamMarks {
  private readonly api = inject(ApiService);
  private readonly sittings = signal<Record<string, SittingSummary[]>>({});

  refresh(examId: string): void {
    this.api.exam(examId).then((standing) => this.sittings.update((all) => ({ ...all, [examId]: standing.sittings })), () => undefined);
  }

  /** Passed, but never with every question right. False while nothing is known. */
  missedSome(examId: string): boolean {
    const passed = (this.sittings()[examId] ?? []).filter((s) => s.passed);
    return passed.length > 0 && !passed.some((s) => s.correct === s.total);
  }
}
