import { DestroyRef, inject } from '@angular/core';

/**
 * Keeps the screen on while the page that calls this is open: a checklist is read with hands on the controls,
 * and a phone that locks in the middle of one is worse than a drained battery. Call it while the page is made.
 *
 * The browser drops the lock whenever the app is hidden, so it is asked for again each time the app comes back.
 * Where the browser has no such lock, or refuses (a low battery), the screen simply behaves as usual.
 */
export function keepScreenAwake(): void {
  if (!('wakeLock' in navigator)) return;
  let lock: WakeLockSentinel | undefined;
  let open = true;

  const ask = (): void => {
    if (document.visibilityState !== 'visible') return;
    navigator.wakeLock
      .request('screen')
      .then((granted) => {
        lock = granted;
        if (!open) void granted.release();
      })
      .catch(() => undefined);
  };

  document.addEventListener('visibilitychange', ask);
  inject(DestroyRef).onDestroy(() => {
    open = false;
    document.removeEventListener('visibilitychange', ask);
    void lock?.release();
  });
  ask();
}
