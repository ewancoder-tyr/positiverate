import { Component, inject, input, signal } from '@angular/core';
import { ApiService } from '../api.service';
import { BrowserSpeech, Spoken } from '../browser-speech.service';
import { InstructorVoice } from '../instructor-voice.service';
import { LineSound, LineSounds } from '../line-sound';

/**
 * A developer's aid: plays one of the instructor's lines as this device would hear it in flight, then says where the audio came from:
 * the chosen voice, fallback audio, Piper, or the browser's own speech when the school has no audio of the line.
 */
@Component({
  selector: 'app-listen-line',
  styleUrl: './listen-line.scss',
  template: `
    <button type="button" [class.playing]="playing()" (click)="play()" title="Listen to this line" aria-label="Listen to this line">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
        <path d="M11 5 6 9H2v6h4l5 4z" />
        <path d="M15.5 8.5a5 5 0 0 1 0 7" />
        <path d="M18.5 5.5a9 9 0 0 1 0 13" />
      </svg>
    </button>
    @if (source(); as s) { <span class="source">{{ s }}</span> }
  `,
})
export class ListenLine {
  readonly text = input.required<string>();
  /** The course whose line it is. Left out, the course on show. */
  readonly course = input<string>();
  /** The voice to say it in. Left out, the one chosen on this device. */
  readonly inVoice = input<string | null>();
  private readonly api = inject(ApiService);
  private readonly voice = inject(InstructorVoice);
  private readonly browser = inject(BrowserSpeech);
  private readonly sounds = inject(LineSounds);

  protected readonly playing = signal(false);
  protected readonly source = signal<string | null>(null);
  private audio?: LineSound;
  private spoken?: Spoken;

  protected async play(): Promise<void> {
    if (this.audio || this.spoken) return this.stop();

    try {
      const sound = this.sounds.open(this.api.speechUrl(this.text(), this.inVoice() ?? this.voice.voiceOf(this.course() ?? this.api.courseId), this.course() ?? this.api.courseId), this.voice.volumePercent() / 100,
        (response) => this.source.set(SOURCES[(response.headers.get('x-speech-source') ?? '').split(':')[0]] ?? 'voice'));
      sound.onended = sound.onerror = () => {
        if (this.audio === sound) this.stop();
      };
      this.audio = sound;
      this.playing.set(true);
      await sound.play();
    } catch {
      this.stop();
      if (!this.browser.available) return this.source.set('no audio');
      // What a student hears in flight for such a line: the browser's own speech.
      this.source.set('browser');
      this.playing.set(true);
      const spoken = this.browser.say(this.text(), this.voice.volumePercent() / 100, () => {
        if (this.spoken === spoken) this.stop();
      });
      this.spoken = spoken;
    }
  }

  private stop(): void {
    this.audio?.stop();
    this.audio = undefined;
    this.spoken?.stop();
    this.spoken = undefined;
    this.playing.set(false);
  }
}

/** Where a line's audio came from, as the server names it, in a word for the page. */
const SOURCES: Record<string, string> = { course: 'voice', shared: 'voice', fallback: 'fallback', other: 'fallback', piper: 'Piper' };
