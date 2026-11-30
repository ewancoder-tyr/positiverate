import { Component, inject, input, output, signal } from '@angular/core';
import { AuthoringApi } from './authoring-api';
import { DraftDetail, HistoryStep } from './contracts';

/** Each step takes back, or makes again, one saved change to one file. Reading the file again is the page's job. */
@Component({
  selector: 'app-draft-history',
  styleUrl: './draft-history.scss',
  template: `
    <button type="button" [disabled]="busy() || disabled() || !draft().undo" (click)="step('undo')" [attr.title]="draft().undo ? 'Takes back the last saved change to ' + draft().undo : 'Nothing to undo'">Undo</button>
    <button type="button" [disabled]="busy() || disabled() || !draft().redo" (click)="step('redo')" [attr.title]="draft().redo ? 'Makes again the change to ' + draft().redo : 'Nothing to redo'">Redo</button>
    @if (said(); as s) { <span class="small muted" role="status">{{ s }}</span> }
  `,
})
export class DraftHistory {
  /** It names the files an undo and a redo would touch. */
  readonly draft = input.required<DraftDetail>();
  readonly disabled = input(false);
  /** Carries the file touched and the course as it is now. */
  readonly stepped = output<HistoryStep>();

  private readonly api = inject(AuthoringApi);
  protected readonly busy = signal(false);
  protected readonly said = signal<string | null>(null);

  protected async step(way: 'undo' | 'redo'): Promise<void> {
    this.busy.set(true);
    try {
      const done = await (way === 'undo' ? this.api.undo(this.draft().id) : this.api.redo(this.draft().id));
      this.said.set(done.path ? `${way === 'undo' ? 'Undone' : 'Done again'}: ${done.path}` : null);
      this.stepped.emit(done);
    } catch (e) {
      this.said.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }
}
