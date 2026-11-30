import { Injectable, inject, signal } from '@angular/core';
import { ApiService } from './api.service';
import { ProgressService } from './progress.service';

/** Repositioning disturbs flight state that add-ons like REP track, so the student always confirms it. */
function confirmReposition(): boolean {
  return window.confirm(
    'Reposition the aircraft?\n\nThis teleports your aircraft and changes its speed, flaps, and trim. It can disrupt REP, career or economy add-ons, and failure tracking.\n\nThis can\'t be undone.',
  );
}

/** A quick start skips the real procedure and changes engine state that add-ons like REP track, so the student confirms it too. */
function confirmEngineStart(): boolean {
  return window.confirm(
    'Start the engine with X-Plane’s quick start?\n\nThe aircraft is not moved. If the engine is already running, nothing changes. A quick start skips the real start procedure and can disrupt REP, career or economy add-ons, and failure tracking.',
  );
}

/** The only way to begin, steer, or end a recording. */
@Injectable({ providedIn: 'root' })
export class RecordingService {
  private readonly api = inject(ApiService);
  private readonly progress = inject(ProgressService);

  /** The recording being canceled, or the last one that was. The server can report it gone before or after it answers the request, and whoever follows it must not open a debrief. */
  readonly canceling = signal<string | null>(null);

  /** The sitting ended by placing the aircraft in flight, to be continued at once: whoever follows it must not open a debrief either. */
  readonly continuing = signal<string | null>(null);

  /**
   * Begins a recording where the aircraft is, or after the set-up, which the student confirms. Resolves to null when they decline.
   * @param engineOnly The set-up only starts the engine (an exercise flown where the aircraft stands), and the question says so.
   * @param level The mastery level to begin at.
   * @param allowFailures The student agreed that the school fails systems of the aircraft during the recording.
   */
  async begin(exerciseId: string, reposition = false, partId?: string, engineOnly = false, level = 1, allowFailures = false): Promise<string | null> {
    if (reposition) {
      if (!(engineOnly ? confirmEngineStart() : confirmReposition())) return null;
      await this.api.setUpAndWait(exerciseId, partId);
    }
    return (await this.api.startAttempt(exerciseId, { autoEnd: this.progress.autoEnd(), partId, cues: this.progress.cues(), level, climb: this.climb(), ...(allowFailures && { allowFailures }) })).id;
  }

  /**
   * Continues an ended recording at the part named, on whatever flight is connected now.
   * Resolves to the id of the new sitting, which is stored separately and shown with the recording it continues.
   */
  resume = async (attemptId: string, partId: string, allowFailures = false) =>
    (await this.api.resumeAttempt(attemptId, { autoEnd: this.progress.autoEnd(), partId, cues: this.progress.cues(), climb: this.climb(), ...(allowFailures && { allowFailures }) })).id;

  /** Places the aircraft for a part, once the student confirms, and begins nothing. Resolves to whether it was placed. */
  async place(exerciseId: string, partId: string): Promise<boolean> {
    if (!confirmReposition()) return false;
    await this.api.setUpAndWait(exerciseId, partId);
    return true;
  }

  /**
   * Placing the aircraft ends the sitting, since the flight is teleported; this then continues the same recording there
   * as a new sitting. Resolves to whether the aircraft was placed.
   */
  async placeAndContinue(attemptId: string, exerciseId: string, partId: string, allowFailures = false): Promise<boolean> {
    if (!confirmReposition()) return false;
    this.continuing.set(attemptId);
    try {
      await this.api.setUpAndWait(exerciseId, partId);
      await this.resume(attemptId, partId, allowFailures);
    } finally {
      this.continuing.set(null);
    }
    return true;
  }

  /** A passed lesson continues one level up, unless the student has hidden the mastery ladder. */
  private climb = () => !this.progress.hideMastery();

  skipStep = (attemptId: string, taskId: string, stepId: string) => this.api.skipStep(attemptId, taskId, stepId);
  /** Restarts the part being flown, or goes to the part named, at the level being flown. */
  anotherTry = (attemptId: string, partId?: string) => this.api.newTry(attemptId, partId);
  finish = (attemptId: string) => this.api.finishAttempt(attemptId);

  /** Cancels without grading, once the student confirms: nothing is kept. Resolves to whether it was canceled. */
  async cancel(attemptId: string): Promise<boolean> {
    if (!window.confirm('Cancel this recording?\n\nIt won\'t be graded or kept, and there is no debrief. Your flight time still counts.')) return false;
    this.canceling.set(attemptId);
    try {
      await this.api.discardAttempt(attemptId);
    } catch (e) {
      this.canceling.set(null);
      throw e;
    }
    return true;
  }

  /** Saves the preference and tells the recording in progress, if there is one. */
  async setAutoEnd(enabled: boolean, attemptId: string | undefined): Promise<void> {
    this.progress.setAutoEnd(enabled);
    if (attemptId) await this.api.setAutoEnd(attemptId, enabled);
  }

  /** The instructor's cues and the step's targets, for the recording in progress. Grading is unaffected. */
  setHelp = (attemptId: string, enabled: boolean) => this.api.setHelp(attemptId, enabled);
}
