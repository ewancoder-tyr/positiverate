import { Component, input, linkedSignal } from '@angular/core';
import { Checklist } from '../../checklist';
import { tidy } from './tidy';

/**
 * Writes the edited checklist into the library, as the one everyone gets. Only the build that `npm run author`
 * makes loads this file, and only there a server answers it (dev/author.mjs).
 */
@Component({
  selector: 'app-save-as-default',
  styles: ':host { display: contents; }',
  template: `
    <button type="button" class="default" [disabled]="!ready()" (click)="save()">Save as default</button>
    @if (said()) {
      <p class="said" role="status">{{ said() }}</p>
    }
  `,
})
export class SaveAsDefault {
  readonly aircraft = input.required<string>();
  readonly checklist = input.required<Checklist>();
  /** There is something to save, and nothing wrong with it. */
  readonly ready = input(false);

  /** How the last save went. It is about one wording, and goes with the next change. */
  protected readonly said = linkedSignal<Checklist, string>({ source: this.checklist, computation: () => '' });

  protected async save(): Promise<void> {
    const { id } = this.checklist();
    try {
      const response = await fetch(`/author/${this.aircraft()}/${id}`, {
        method: 'PUT',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify(tidy(this.checklist())),
      });
      const failure = response.ok ? '' : (await response.text()) || `Unable: the server answered ${response.status}.`;
      this.said.set(failure || `Saved to library/${this.aircraft()}/${id}.json.`);
    } catch {
      this.said.set('Unable: the author server does not answer.');
    }
  }
}
