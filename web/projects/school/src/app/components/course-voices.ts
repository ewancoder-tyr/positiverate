import { Component, OnDestroy, effect, inject, input, signal, untracked } from '@angular/core';
import { ApiService } from '../api.service';
import { CourseVoiceChoice } from '../api/contracts';
import { ControlService } from '../control.service';
import { InstructorVoice } from '../instructor-voice.service';
import { LineSound, LineSounds } from '../line-sound';

/** Decimal, as download sizes are quoted. */
const MB = 1_000_000;

/**
 * A course comes with one voice and a sample of the others; a voice can be chosen only once it is downloaded. The synthetic voice is always there.
 * Shown where there is more than one voice.
 */
@Component({
  selector: 'app-course-voices',
  template: `
    @if (voices().length > 1) {
      <div class="voices" role="radiogroup" aria-label="Instructor’s voice in this course">
        <span class="muted small heading">Voice</span>
        @for (v of voices(); track v.id) {
          <div class="voice" [class.to-download]="v.state === 'download'">
            <label class="toggle">
              <input type="radio" [name]="'voice-' + course()" [disabled]="v.state === 'download'" [checked]="v.id === chosen()" (change)="voice.setVoice(course(), v.id)" />
              {{ v.label }}
            </label>
            @if (v.sample) {
              <button type="button" class="listen" [attr.aria-label]="(playing() === v.id ? 'Stop ' : 'Listen to ') + v.label" (click)="listen(v)">{{ playing() === v.id ? 'Stop' : 'Listen' }}</button>
            }
            @if (v.state === 'download') {
              <button type="button" class="get" [disabled]="control.readOnly() || !!downloading()" (click)="download(v)">
                {{ downloading() === v.id ? 'Downloading…' : 'Download' }}@if (size(v); as s) { <span class="muted"> · {{ s }}</span> }
              </button>
            } @else if (v.removable) {
              <button type="button" class="listen" [disabled]="control.readOnly() || !!downloading()" (click)="remove(v)">Remove</button>
            }
          </div>
        }
        @if (problem(); as p) { <p class="problem" role="alert">{{ p }}</p> }
      </div>
    }
  `,
  styleUrl: './course-voices.scss',
})
export class CourseVoices implements OnDestroy {
  private readonly api = inject(ApiService);
  private readonly sounds = inject(LineSounds);
  protected readonly voice = inject(InstructorVoice);
  protected readonly control = inject(ControlService);

  readonly course = input.required<string>();
  protected readonly voices = signal<CourseVoiceChoice[]>([]);
  /** The id of the voice whose sample is playing. */
  protected readonly playing = signal<string | null>(null);
  /** The id of the voice being downloaded or removed. */
  protected readonly downloading = signal<string | null>(null);
  protected readonly problem = signal<string | null>(null);
  private sound?: LineSound;

  constructor() {
    effect(() => {
      this.course();
      untracked(() => void this.read());
    });
  }

  ngOnDestroy(): void {
    this.sound?.stop();
  }

  /** The chosen voice when it is downloaded, else the first, which is the one the course came with. */
  protected chosen(): string | undefined {
    const here = this.voices().filter((v) => v.state !== 'download');
    const id = this.voice.voiceOf(this.course());
    return here.some((v) => v.id === id) ? id! : here[0]?.id;
  }

  protected size(v: CourseVoiceChoice): string | null {
    return v.size === undefined ? null : v.size < MB ? 'under 1 MB' : `${Math.round(v.size / MB)} MB`;
  }

  /** Pressing again stops it. One sample plays at a time. */
  protected listen(v: CourseVoiceChoice): void {
    const was = this.playing();
    this.sound?.stop();
    this.sound = undefined;
    this.playing.set(null);
    if (was === v.id) return;

    const sound = this.sounds.open(this.api.voiceSampleUrl(this.course(), v.id), this.voice.volumePercent() / 100);
    const done = () => {
      if (this.sound === sound) this.playing.set(null);
    };
    sound.onended = sound.onerror = done;
    this.sound = sound;
    this.playing.set(v.id);
    sound.play().catch(done);
  }

  protected async download(v: CourseVoiceChoice): Promise<void> {
    await this.change(v, () => this.api.installVoice(this.course(), v.id));
  }

  protected async remove(v: CourseVoiceChoice): Promise<void> {
    if (!window.confirm(`Remove the voice ${v.label} from this course?\n\nIt can be downloaded again.`)) return;
    await this.change(v, () => this.api.removeVoice(this.course(), v.id));
  }

  private async change(v: CourseVoiceChoice, act: () => Promise<unknown>): Promise<void> {
    this.downloading.set(v.id);
    this.problem.set(null);
    try {
      await act();
      await this.read();
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.downloading.set(null);
    }
  }

  private async read(): Promise<void> {
    try {
      this.voices.set(await this.api.courseVoices(this.course()));
    } catch {
      // Without the list there is nothing to choose, and the course's first voice is used.
    }
  }
}
