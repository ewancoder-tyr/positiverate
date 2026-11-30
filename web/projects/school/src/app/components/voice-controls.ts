import { Component, inject } from '@angular/core';
import { InstructorVoice } from '../instructor-voice.service';

@Component({
  selector: 'app-voice-controls',
  template: `
    <label class="toggle"><input type="checkbox" [checked]="voice.enabled()" (change)="voice.setEnabled(!voice.enabled())" /> Voice instruction</label>
    <label class="volume small muted">
      <span class="mono">{{ voice.volumePercent() }}%</span>
      <input type="range" min="0" max="100" step="5" [value]="voice.volumePercent()" [disabled]="!voice.enabled()" aria-label="Voice volume" (input)="setVolume($event)" />
    </label>
  `,
  styleUrl: './voice-controls.scss',
})
export class VoiceControls {
  protected readonly voice = inject(InstructorVoice);

  protected setVolume(event: Event): void {
    this.voice.setVolume(Number((event.target as HTMLInputElement).value));
  }
}
