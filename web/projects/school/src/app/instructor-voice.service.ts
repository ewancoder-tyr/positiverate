import { Injectable, inject, signal } from '@angular/core';
import { ApiService } from './api.service';
import { BrowserSpeech, Spoken } from './browser-speech.service';
import { Prompt } from './api/contracts';
import { LineSound, LineSounds } from './line-sound';
import { SettingsService } from './settings.service';

const VOICE = 'settings.voice';
const VOLUME = 'settings.voiceVolume';
const VOICE_ID = 'settings.voiceId';
const VOICE_IDS = 'settings.voiceIds';
const DEFAULT_VOLUME_PERCENT = 20;

/**
 * Speaks the instructor's prompts. The server decides what is said and when; this plays the newest prompt and shows it as text.
 * - A newer prompt cuts off the one playing: its step is done (several steps can pass within a second in a spin).
 * - A line marked inFull (a try's score and verdict) is heard to its end, in order, and the newest ordinary line waits behind it.
 * - A cue never cuts off an instruction: it waits for the line to end, and is dropped while an instruction is waiting. An instruction cuts off a cue.
 * - A press that changes the subject (another part, a new try) cuts off whatever is playing or waiting.
 *
 * The audio is asked for the course being flown. A line with no audio is said by BrowserSpeech, so the instructor is never silent.
 */
@Injectable({ providedIn: 'root' })
export class InstructorVoice {
  private readonly api = inject(ApiService);
  private readonly settings = inject(SettingsService);
  private readonly browser = inject(BrowserSpeech);
  private readonly sounds = inject(LineSounds);

  readonly enabled = signal(this.settings.flag(VOICE, true));
  readonly volumePercent = signal(this.settings.number(VOLUME, DEFAULT_VOLUME_PERCENT, 0, 100));
  /** By course id. A course with no choice falls back to the device-wide choice (`settings.voiceId`), then to the course's first voice. */
  private readonly voiceIds = signal<Record<string, string>>(this.storedVoices());
  private readonly earlierVoiceId = this.settings.text(VOICE_ID);
  /** The prompt now in force, for display. */
  readonly latest = signal<string | null>(null);

  private flightId: string | null = null;
  private lastNumber: number | null = null;
  /** Lines to be heard in full, in the order said. */
  private queue: Prompt[] = [];
  /** The newest ordinary line, said once the queue is empty. */
  private waiting: Prompt | null = null;
  private playing: { audio: LineSound; prompt: Prompt; spoken?: Spoken } | null = null;
  /** The course of the recording the prompts belong to. Null until one is seen: the course on show is used. */
  private courseId: string | null = null;

  /**
   * Speaks the prompts not heard yet.
   * @param press How many times the student has pressed something that changes the subject. Lines from before the latest press are dropped.
   * @param courseId The course of the recording in progress, which may not be the one on show. Left out, the last one seen stays.
   */
  hear(flightId: string | undefined, prompts: Prompt[], press = 0, courseId?: string): void {
    if (courseId) this.courseId = courseId;
    const newest = prompts.at(-1)?.number ?? 0;
    // On a new flight, or a page opened mid-flight, earlier prompts are history: only what comes next is spoken.
    if (flightId !== this.flightId || this.lastNumber === null) {
      this.flightId = flightId ?? null;
      this.lastNumber = newest;
      this.latest.set(null);
      this.silence();
      return;
    }

    const fresh = prompts.filter((p) => p.number > this.lastNumber!);
    this.lastNumber = Math.max(this.lastNumber, newest);
    if (fresh.length) {
      this.latest.set(fresh.at(-1)!.text);
      if (this.enabled()) {
        for (const prompt of fresh) {
          if (prompt.inFull) {
            this.queue.push(prompt);
            // An ordinary line from before it is stale.
            this.waiting = null;
          } else if (!prompt.cue || !this.waiting || this.waiting.cue) {
            // A cue never takes the place of an instruction that has not been said yet.
            this.waiting = prompt;
          }
        }
        // Only an instruction cuts in, or a newer cue on an older one: a cue waits for an instruction to be heard to its end.
        const cuts = fresh.some((p) => !p.inFull && !p.cue) || !!this.playing?.prompt.cue;
        if (cuts && this.playing && !this.playing.prompt.inFull) this.stopPlaying();
      }
    }
    this.queue = this.queue.filter((p) => p.press >= press);
    if (this.waiting && this.waiting.press < press) this.waiting = null;
    if (this.playing && this.playing.prompt.press < press) this.stopPlaying();
    this.playNext();
  }

  /** Has the server prepare the audio ahead of time, so the first prompt isn't late. */
  preload(prompts: string[]): void {
    if (this.enabled()) prompts.forEach((text) => void fetch(this.url(text, this.api.courseId)).catch(() => undefined));
  }

  setEnabled(enabled: boolean): void {
    this.enabled.set(enabled);
    this.settings.save(VOICE, enabled);
    if (!enabled) this.silence();
  }

  /** Null is no choice: the school then uses the course's first voice. */
  voiceOf(courseId: string | null | undefined): string | null {
    return (courseId ? this.voiceIds()[courseId] : undefined) ?? this.earlierVoiceId;
  }

  setVoice(courseId: string, voiceId: string): void {
    this.voiceIds.update((chosen) => ({ ...chosen, [courseId]: voiceId }));
    this.settings.save(VOICE_IDS, JSON.stringify(this.voiceIds()));
  }

  private storedVoices(): Record<string, string> {
    try {
      const stored: unknown = JSON.parse(this.settings.text(VOICE_IDS) ?? '{}');
      return stored && typeof stored === 'object' && !Array.isArray(stored) ? Object.fromEntries(Object.entries(stored).filter(([, id]) => typeof id === 'string')) as Record<string, string> : {};
    } catch {
      return {};
    }
  }

  setVolume(percent: number): void {
    this.volumePercent.set(percent);
    this.settings.save(VOLUME, percent);
  }

  private silence(): void {
    this.queue = [];
    this.waiting = null;
    this.stopPlaying();
  }

  private url(text: string, courseId: string | null): string {
    return this.api.speechUrl(text, this.voiceOf(courseId), courseId);
  }

  private stopPlaying(): void {
    if (!this.playing) return;
    const { audio, spoken } = this.playing;
    this.playing = null;
    spoken?.stop();
    audio.stop();
  }

  private playNext(): void {
    if (this.playing) return;
    const prompt = this.queue.shift() ?? this.waiting;
    if (!prompt) return;
    if (prompt === this.waiting) this.waiting = null;

    const audio = this.sounds.open(this.url(prompt.text, this.courseId ?? this.api.courseId), this.volumePercent() / 100);
    const playing: { audio: LineSound; prompt: Prompt; spoken?: Spoken } = { audio, prompt };
    this.playing = playing;
    const done = () => {
      // A line cut off has already been replaced by the next one.
      if (this.playing !== playing) return;
      this.playing = null;
      this.playNext();
    };
    audio.onended = done;
    // No audio (or the school can't be reached): the browser says it.
    const sayIt = () => {
      if (this.playing !== playing || playing.spoken) return;
      playing.spoken = this.browser.say(prompt.text, this.volumePercent() / 100, done);
    };
    audio.onerror = sayIt;
    // A browser that blocks audio before the page was touched blocks speech too. Any other failure is audio that could not be had or played.
    audio.play().catch((e: unknown) => ((e as { name?: string } | null)?.name === 'NotAllowedError' ? done() : sayIt()));
  }
}
