import { Component, inject, signal } from '@angular/core';
import { ApiService } from '../api.service';
import { ControlService } from '../control.service';

/**
 * For a school started with no window to close, such as the AppImage. Shown only when the program running the school offers it;
 * a school on a server never does.
 */
@Component({
  selector: 'app-quit-school',
  styleUrl: './quit-school.scss',
  template: `
    @if (offered()) {
      <section class="panel quit">
        <h2>Quit</h2>
        @if (stopped()) {
          <p class="small" role="status">The school has stopped. You can close this tab.</p>
        } @else {
          <p class="muted small">Stops the school on this computer. Start it again from your applications menu.</p>
          <button type="button" class="ghost" [disabled]="control.readOnly() || busy()" (click)="quit()">Quit the school</button>
          @if (problem(); as p) { <p class="problem small" role="alert">{{ p }}</p> }
        }
      </section>
    }
  `,
})
export class QuitSchool {
  private readonly api = inject(ApiService);
  protected readonly control = inject(ControlService);
  protected readonly offered = signal(false);
  protected readonly stopped = signal(false);
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);

  constructor() {
    this.api.host().then((h) => this.offered.set(h.canQuit), () => this.offered.set(false));
  }

  protected async quit(): Promise<void> {
    if (!window.confirm('Quit the school?')) return;
    this.busy.set(true);
    this.problem.set(null);
    try {
      await this.api.quit();
      this.stopped.set(true);
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }
}
