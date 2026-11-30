import { Component, input } from '@angular/core';
import { PlaneGlyph } from 'ui';

@Component({
  selector: 'app-loading-flight',
  imports: [PlaneGlyph],
  template: `
    <div class="loading" role="status">
      <div class="track" aria-hidden="true">
        <app-plane-glyph class="plane" />
      </div>
      <p class="muted">{{ label() }}</p>
    </div>
  `,
  styleUrl: './loading-flight.scss',
})
export class LoadingFlight {
  /** What is on its way, as a sentence. */
  readonly label = input('Standby.');
}
