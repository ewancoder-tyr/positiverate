import { Injectable, Signal, WritableSignal, inject, signal } from '@angular/core';
import { ApiService, AttemptSummary, ExerciseSpec } from './api.service';
import { partsOf } from './components/parts';
import { MasteryStanding, masteryOf } from './mastery';
import { ProgressService } from './progress.service';

/** How an exercise flown in parts stands for the student, from their recordings of it. */
export interface PartsStanding {
  /** One recording holds every part passed. */
  complete: boolean;
  /** The latest recording, when it still lacks a part: it can be continued. */
  resumable?: AttemptSummary;
  /** The parts that count as passed: those of the recording that can be continued, or all of them once a recording holds every part. */
  passed: ReadonlySet<string>;
  scores: ReadonlyMap<string, number>;
  mastery: MasteryStanding;
}

const NOTHING: PartsStanding = { complete: false, passed: new Set(), scores: new Map(), mastery: { level: 0, captain: false } };

/**
 * An exercise in parts is passed by one recording in which every part is passed: parts passed in different recordings don't add up.
 * A recording that lacks a part can be continued at any time. Each continuation is stored separately, and the server shows them as one recording.
 */
@Injectable({ providedIn: 'root' })
export class PartsProgressService {
  private readonly api = inject(ApiService);
  private readonly progress = inject(ProgressService);
  private readonly standings = new Map<string, WritableSignal<PartsStanding>>();

  /** NOTHING until refresh() has read the server. */
  standing(exerciseId: string): Signal<PartsStanding> {
    let known = this.standings.get(exerciseId);
    if (!known) this.standings.set(exerciseId, (known = signal(NOTHING)));
    return known;
  }

  /** Also marks the lesson done when a recording holds every part. Resolves to whether one does. */
  async refresh(spec: ExerciseSpec): Promise<boolean> {
    const attempts = await this.api.attempts(spec.exerciseId).catch(() => [] as AttemptSummary[]);
    const parts = partsOf(spec);
    const full = attempts.find((a) => a.passed);
    const latest = attempts[0];
    const resumable = latest && !latest.passed ? latest : undefined;
    const counted = resumable ?? full;
    this.standing(spec.exerciseId);
    this.standings.get(spec.exerciseId)!.set({
      complete: !!full,
      resumable,
      passed: new Set(resumable ? resumable.partsPassed : full ? parts.map((p) => p.id) : []),
      scores: new Map(Object.entries(counted?.partScores ?? {})),
      mastery: masteryOf(attempts),
    });
    // Any way of flying a lesson passes it.
    if (full) this.progress.markDone(spec.alternativeOf ?? spec.exerciseId);
    return !!full;
  }
}
