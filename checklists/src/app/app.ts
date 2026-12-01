import { Component, inject, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { SwUpdate } from '@angular/service-worker';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
  styleUrl: './app.scss',
  template: `
    <router-outlet />
    @if (updateReady()) {
      <div class="update" role="status">
        <span>A new version is ready.</span>
        <button type="button" (click)="reload()">Reload</button>
      </div>
    }
  `,
})
export class App {
  private readonly updates = inject(SwUpdate);
  /**
   * True once a newer version is downloaded and waiting. The service worker keeps serving the version the app
   * started with, so its files always match each other, and the new one takes over on the next start. The app
   * offers that now and never reloads by itself in the middle of a checklist.
   */
  protected readonly updateReady = signal(false);

  constructor() {
    if (!this.updates.isEnabled) return;
    this.updates.versionUpdates.subscribe((event) => {
      if (event.type === 'VERSION_READY') this.updateReady.set(true);
    });
    // An installed app can stay open for days: look for a new version each time it comes back into view.
    document.addEventListener('visibilitychange', () => {
      if (document.visibilityState === 'visible') this.updates.checkForUpdate().catch(() => undefined);
    });
  }

  protected reload(): void {
    document.location.reload();
  }
}
