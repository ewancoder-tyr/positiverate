import { DOCUMENT } from '@angular/common';
import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { ApiService } from './api.service';
import { StudentPreferences, StudentState } from './api/contracts';
import { ControlService } from './control.service';
import { LiveService } from './live.service';
import { SyllabusService } from './syllabus.service';

const NOTHING: StudentState = { done: {}, preferences: {} };
const PROBLEM_SHOWN_MS = 6000;

/**
 * The student's progress and preferences. The server keeps them, so every device shows the same:
 * a change made here is sent at once, and one made on another device arrives through the live state.
 */
@Injectable({ providedIn: 'root' })
export class ProgressService {
  private readonly api = inject(ApiService);
  private readonly live = inject(LiveService);
  private readonly control = inject(ControlService);
  private readonly syllabus = inject(SyllabusService);
  private readonly state = signal<StudentState>(NOTHING);
  private readonly page = inject(DOCUMENT).defaultView;

  /** Counts the changes sent, so an older answer never replaces a newer one. */
  private changes = 0;
  private pending = 0;
  private seenVersion: number | undefined;

  /** Lessons open one at a time. On by default. */
  readonly lockStages = computed(() => this.state().preferences.lockLessons ?? true);
  readonly welcomed = computed(() => this.state().preferences.welcomed ?? false);
  /** A recording ends a little after everything in it is done. */
  readonly autoEnd = computed(() => this.state().preferences.autoEnd ?? false);
  /** The instructor names a target missed for a few seconds. On by default. */
  readonly cues = computed(() => this.state().preferences.cues ?? true);
  /** Lessons show only passed or not passed. */
  readonly hideMastery = computed(() => this.state().preferences.hideMastery ?? false);
  /** The name for the certificate. Empty until given. */
  readonly pilotName = computed(() => this.state().preferences.pilotName ?? '');
  /** Why the last change couldn't be saved. Cleared after a few seconds. */
  readonly problem = signal<string | null>(null);

  readonly doneCount = computed(() => this.syllabus.exercises.filter((e) => this.state().done[e.id]).length);
  get total(): number {
    return this.syllabus.exercises.length;
  }
  readonly nextUp = computed(() => this.syllabus.exercises.find((e) => !this.state().done[e.id]));

  constructor() {
    // The server raises the version whenever progress changes, on any device.
    effect(() => {
      const version = this.live.state()?.studentVersion;
      if (version === undefined) return;
      const changed = this.seenVersion !== undefined && version !== this.seenVersion;
      this.seenVersion = version;
      if (changed) untracked(() => void this.refresh());
    });
  }

  async load(): Promise<void> {
    await this.refresh();
  }

  setLockStages = (locked: boolean) => this.savePreferences({ lockLessons: locked });
  setAutoEnd = (enabled: boolean) => this.savePreferences({ autoEnd: enabled });
  setCues = (enabled: boolean) => this.savePreferences({ cues: enabled });
  setHideMastery = (hidden: boolean) => this.savePreferences({ hideMastery: hidden });
  setPilotName = (name: string) => this.savePreferences({ pilotName: name.trim() || undefined });

  /**
   * Saved for the student, so every device follows, then the app is loaded again in that course.
   * The server refuses, with the reason, while an exercise is being recorded.
   */
  async chooseCourse(courseId: string, open = '/plan'): Promise<void> {
    await this.api.savePreferences({ ...this.state().preferences, activeCourse: courseId });
    this.page?.location.assign(open);
  }

  markWelcomed(): void {
    if (!this.welcomed()) this.savePreferences({ welcomed: true });
  }

  /** A lesson opens once every lesson before it is done. Finished ones stay open. */
  isLocked(id: string): boolean {
    if (!this.lockStages() || this.isDone(id)) return false;
    const index = this.syllabus.exercises.findIndex((e) => e.id === id);
    return this.syllabus.exercises.slice(0, Math.max(index, 0)).some((e) => !this.isDone(e.id));
  }

  isDone(id: string): boolean {
    return !!this.state().done[id];
  }

  doneAt(id: string): string | undefined {
    return this.state().done[id];
  }

  /** For a lesson the school finds done, as after a passed debrief. A read-only device leaves that to the one in control. */
  markDone(id: string): void {
    if (!this.isDone(id) && !this.control.readOnly()) this.toggle(id);
  }

  toggle(id: string): void {
    const done = { ...this.state().done };
    const nowDone = !done[id];
    if (nowDone) done[id] = new Date().toISOString();
    else delete done[id];
    void this.change({ ...this.state(), done }, () => this.api.setLessonDone(id, nowDone));
  }

  private savePreferences(changed: StudentPreferences): void {
    const preferences = { ...this.state().preferences, ...changed };
    void this.change({ ...this.state(), preferences }, () => this.api.savePreferences(preferences));
  }

  /** Shows a change at once and sends it. When the server refuses, the page goes back to what the server holds. */
  private async change(expected: StudentState, send: () => Promise<StudentState>): Promise<void> {
    this.state.set(expected);
    const mine = ++this.changes;
    this.pending++;
    let refused = false;
    try {
      const answer = await send();
      if (mine === this.changes) this.state.set(answer);
    } catch (e) {
      refused = true;
      this.showProblem((e as Error).message);
    } finally {
      this.pending--;
    }
    if (refused && mine === this.changes) await this.refresh();
  }

  /** For a change made outside this service, such as a passed exam. */
  reload = () => this.refresh();

  private async refresh(): Promise<void> {
    const before = this.changes;
    try {
      const state = await this.api.student();
      // Another course was chosen on another device: everything on show is about the old one, so the app is reloaded.
      if (this.api.courseId !== null && state.course && state.course !== this.api.courseId) return void this.page?.location.reload();
      // A change made meanwhile is newer than this answer, and brings its own.
      if (before === this.changes && this.pending === 0) this.state.set(state);
    } catch {
      // The server can't be reached. The page keeps what it has.
    }
  }

  private showProblem(message: string): void {
    this.problem.set(message);
    setTimeout(() => this.problem.update((shown) => (shown === message ? null : shown)), PROBLEM_SHOWN_MS);
  }
}
