import { Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { ApiService } from '../api.service';
import { PiperStatus, VoicingState } from '../api/contracts';
import { RequestState } from '../request-state';

const ASK_EVERY_MS = 1000;

/**
 * Piper's audio goes to the course's fallback folder, which is heard only where no recorded voice speaks the line.
 * The paths are never set from here: the school has no login, and a page must not name a program for it to run.
 */
@Component({
  selector: 'app-voice-piper',
  styleUrl: './voice-piper.scss',
  template: `
    <section class="panel piper">
      <h2>Voice it with Piper</h2>
      @if (piper().available) {
        <p class="muted small">
          Piper is a free program that speaks on this computer. The school found it, and can speak the lines of this course that have no audio.
          The audio is kept with the course as its fallback, and a recorded voice is always used before it. It uses the whole processor, so not while you fly.
        </p>
        @if (state(); as s) {
          @if (s.running && s.courseId === courseId()) {
            <div class="bar" role="progressbar" [attr.aria-valuenow]="s.done" aria-valuemin="0" [attr.aria-valuemax]="s.total"><i [style.width.%]="s.total ? (s.done / s.total) * 100 : 0"></i></div>
            <p class="small" role="status">Speaking: {{ s.done }} of {{ s.total }} lines. <button type="button" class="quiet" (click)="stop()">Stop</button></p>
          } @else if (s.running) {
            <p class="small" role="status">Another course is being voiced now ({{ s.done }} of {{ s.total }} lines). <button type="button" class="quiet" (click)="stop()">Stop it</button></p>
          } @else if (s.message && s.courseId === courseId()) {
            <p class="small" [class.problem]="s.failed" role="status">{{ s.message }}</p>
          }
        }
        @if (!state()?.running) {
          <div class="actions">
            <button type="button" class="ghost" [disabled]="disabled() || request.busy() || !silent()" (click)="start()">Voice the missing lines with Piper ({{ silent() }})</button>
          </div>
        }
        @if (request.error(); as e) { <p class="problem" role="alert">{{ e }}</p> }
        <p class="muted small">
          Using <span class="mono path">{{ piper().piper }}</span> with the voice <span class="mono path">{{ piper().model }}</span>.
          A Piper voice has a licence of its own, and some are trained on recordings that do not allow commercial use: check it before you share a course voiced with it.
        </p>
      } @else {
        <p class="small">{{ piper().problem }}</p>
        <p class="muted small">
          Piper is a free program that speaks on your own computer (search for “Piper text to speech”, by rhasspy). With it the school can voice every line of this course in one press.
          It needs three things: the Piper program, a voice for it (an <span class="mono">.onnx</span> file with its <span class="mono">.onnx.json</span> beside it), and <span class="mono">lame</span> or <span class="mono">ffmpeg</span> to make mp3 files.
        </p>
        <ul class="muted small systems">
          <li><b>Linux:</b> install your system’s package for Piper (often <span class="mono">piper-tts</span>) and <span class="mono">lame</span>, or download Piper and unpack it anywhere.</li>
          <li><b>Windows:</b> download Piper for Windows and unpack it, and get <span class="mono">lame.exe</span> or <span class="mono">ffmpeg.exe</span>.</li>
          <li><b>macOS:</b> Piper may not work on a Mac. If it does not, record the lines yourself or use the block below.</li>
        </ul>
        <p class="muted small">
          The school looks for <span class="mono">piper-tts</span> or <span class="mono">piper</span>, and for <span class="mono">lame</span> or <span class="mono">ffmpeg</span>, among the programs of your system.
          To say where they are yourself, set <span class="mono">Speech:PiperPath</span>, <span class="mono">Speech:VoicePath</span>, and <span class="mono">Speech:EncoderPath</span>
          in <span class="mono">appsettings.json</span> beside the program and start the school again. They can’t be set from this page.
        </p>
        <button type="button" class="quiet" [disabled]="request.busy()" (click)="look.emit()">Look for Piper again</button>
      }
    </section>
  `,
})
export class VoicePiper {
  readonly courseId = input.required<string>();
  readonly piper = input.required<PiperStatus>();
  /** How many lines have no audio at all. */
  readonly silent = input.required<number>();
  readonly disabled = input(false);
  /** Lines were made: the page reads the course's lines again. */
  readonly made = output<void>();
  readonly look = output<void>();

  private readonly api = inject(ApiService);
  protected readonly request = new RequestState();
  protected readonly state = signal<VoicingState | null>(null);
  private timer?: ReturnType<typeof setTimeout>;
  /** Undefined until the first answer, which only says where the voicing stands: no line was made because of it. */
  private lastDone?: number;
  private destroyed = false;

  constructor() {
    // A voicing started earlier, or on another device, is shown too.
    void this.ask();
    inject(DestroyRef).onDestroy(() => {
      this.destroyed = true;
      clearTimeout(this.timer);
    });
  }

  protected start(): Promise<boolean> {
    return this.request.run(async () => {
      this.lastDone = 0;
      this.state.set(await this.api.voiceWithPiper(this.courseId()));
      this.follow();
    });
  }

  protected stop(): Promise<boolean> {
    return this.request.run(async () => this.state.set(await this.api.stopVoicing()));
  }

  /** Asks again a moment later for as long as the voicing runs. */
  private async ask(): Promise<void> {
    try {
      const state = await this.api.voicing();
      if (this.destroyed) return;
      this.state.set(state);
      if (state.courseId === this.courseId() && state.done !== this.lastDone) {
        if (this.lastDone !== undefined) this.made.emit();
        this.lastDone = state.done;
      }
      if (state.running) this.follow();
    } catch {
      // The school did not answer, which the page says elsewhere. A voicing that was running is asked about again.
      if (this.state()?.running) this.follow();
    }
  }

  private follow(): void {
    if (this.destroyed) return;
    clearTimeout(this.timer);
    this.timer = setTimeout(() => void this.ask(), ASK_EVERY_MS);
  }
}
