import { signal } from '@angular/core';

/** Busy and error for a component's requests. */
export class RequestState {
  readonly busy = signal(false);
  /** Why the last request failed, fit to show. */
  readonly error = signal<string | null>(null);

  /** Resolves to whether the request went through. */
  async run(action: () => Promise<unknown>): Promise<boolean> {
    this.busy.set(true);
    this.error.set(null);
    try {
      await action();
      return true;
    } catch (e) {
      this.error.set((e as Error).message);
      return false;
    } finally {
      this.busy.set(false);
    }
  }
}
