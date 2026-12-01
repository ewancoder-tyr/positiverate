import { Injectable, signal } from '@angular/core';

/** `browser`: the browser has an install dialog the page may open. `manual`: the Share menu (iPhone and iPad). */
export type InstallWay = 'browser' | 'manual';

/** Sent by Chrome, Edge, and Samsung Internet to a page they consider installable. No other browser has it. */
interface BeforeInstallPromptEvent extends Event {
  /** Opens the browser's install dialog. Works once per event, and only from a tap. */
  prompt(): Promise<unknown>;
}

/**
 * How the app can be installed from where it is open now, if at all.
 *
 * No browser opens its install dialog by itself: Chrome and its relatives tell the page that it could be
 * installed and leave the asking to a button of the page. Safari on iPhone and iPad has no dialog, so there
 * the page can only say where "Add to Home Screen" is. Firefox has neither, and nothing is offered.
 */
@Injectable({ providedIn: 'root' })
export class InstallOffer {
  readonly way = signal<InstallWay | undefined>(undefined);
  private promptEvent?: BeforeInstallPromptEvent;

  constructor() {
    if (isInstalled()) return;
    window.addEventListener('beforeinstallprompt', (event) => {
      // Keeps Chrome on Android from showing a bar of its own.
      event.preventDefault();
      this.promptEvent = event as BeforeInstallPromptEvent;
      this.way.set('browser');
    });
    window.addEventListener('appinstalled', () => this.way.set(undefined));
    if (isIos()) this.way.set('manual');
  }

  /** Must be called from a tap: the browser refuses it otherwise. */
  install(): void {
    const event = this.promptEvent;
    this.promptEvent = undefined;
    this.way.set(undefined);
    event?.prompt().catch(() => undefined);
  }
}

function isInstalled(): boolean {
  // `standalone` is Safari's own flag for a page opened from the home screen.
  const safari = (navigator as Navigator & { standalone?: boolean }).standalone === true;
  return safari || window.matchMedia('(display-mode: standalone)').matches;
}

function isIos(): boolean {
  // An iPad says it is a Mac; a Mac has no touch screen.
  return (
    /iPhone|iPad|iPod/.test(navigator.userAgent) ||
    (/Macintosh/.test(navigator.userAgent) && navigator.maxTouchPoints > 1)
  );
}
