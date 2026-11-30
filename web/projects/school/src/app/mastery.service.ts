import { Injectable, inject, signal } from '@angular/core';
import { ApiService } from './api.service';
import { MasteryStanding } from './api/contracts';
import { ProgressService } from './progress.service';
import { SyllabusService } from './syllabus.service';

const UNRANKED: MasteryStanding = { level: 0, captain: false };

/** How far up its ladder each lesson has been passed, and what that makes of a stage. */
@Injectable({ providedIn: 'root' })
export class MasteryService {
  private readonly api = inject(ApiService);
  private readonly syllabus = inject(SyllabusService);
  private readonly progress = inject(ProgressService);
  private readonly levels = signal<Record<string, MasteryStanding>>({});

  /** Off when the student sees only passed or not passed. */
  readonly shown = () => !this.progress.hideMastery();

  refresh(): void {
    this.api.mastery().then((levels) => this.levels.set(levels), () => undefined);
  }

  /** Only a flown, graded lesson has a ladder, and not one marked noLadder. */
  hasLadder(id: string): boolean {
    const kind = this.syllabus.exerciseById(id)?.kind;
    return (kind === 'effect' || kind === 'maneuver') && !this.syllabus.spec(id)?.noLadder;
  }

  /** Level 0 until a recording has passed the lesson. */
  of(id: string): MasteryStanding {
    const ways = this.syllabus.waysOf(id).map((e) => this.levels()[e.exerciseId]).filter((m) => m !== undefined);
    return ways.reduce((best, m) => (m.level > best.level || (m.level === best.level && m.captain) ? m : best), this.levels()[id] ?? UNRANKED);
  }

  /**
   * The level of its least-practiced lesson: a stage is only as solid as the weakest thing in it.
   * Captain only when every lesson is. Null for a stage with no lesson that has a ladder.
   */
  ofStage(stage: number): MasteryStanding | null {
    const lessons = this.syllabus.exercises.filter((e) => e.stage === stage && this.hasLadder(e.id)).map((e) => this.of(e.id));
    if (!lessons.length) return null;
    return { level: Math.min(...lessons.map((l) => l.level)), captain: lessons.every((l) => l.captain) };
  }
}
