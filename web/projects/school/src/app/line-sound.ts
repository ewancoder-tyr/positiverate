import { Injectable } from '@angular/core';
import { playable } from './opus-audio';

/** The audio of one spoken line: fetched, made playable whatever format the school keeps it in (opus-audio.ts), and played once. */
export class LineSound {
  onended: (() => void) | null = null;
  /** The audio failed after it had started. A failure to start rejects play(). */
  onerror: (() => void) | null = null;

  private audio?: HTMLAudioElement;
  private blobUrl?: string;
  private stopped = false;

  /**
   * @param volume From 0 to 1.
   * @param answered Called with the school's response before it is played: its headers say where the sound comes from.
   */
  constructor(readonly src: string, private readonly volume: number, private readonly answered?: (response: Response) => void) {}

  /**
   * Resolves once the sound plays, or at once when the line was stopped meanwhile.
   * @throws What the browser's play throws (NotAllowedError when the page may not play yet), or an error when the school has
   * no audio of the line or it can't be made playable.
   */
  async play(): Promise<void> {
    const response = await fetch(this.src);
    if (!response.ok) throw new Error('The school has no audio of the line.');
    this.answered?.(response);
    const sound = await playable(response);
    if (this.stopped) return;

    this.blobUrl = URL.createObjectURL(sound);
    const audio = new Audio(this.blobUrl);
    audio.volume = this.volume;
    audio.onended = () => {
      this.release();
      this.onended?.();
    };
    audio.onerror = () => {
      this.release();
      this.onerror?.();
    };
    this.audio = audio;
    await audio.play();
  }

  /** Nothing is reported after it. */
  stop(): void {
    this.stopped = true;
    this.onended = this.onerror = null;
    if (!this.audio) return;
    this.audio.onended = this.audio.onerror = null;
    this.audio.pause();
    this.audio.removeAttribute('src');
    this.release();
  }

  private release(): void {
    if (this.blobUrl) URL.revokeObjectURL(this.blobUrl);
    this.blobUrl = undefined;
  }
}

/** A service only so that a test can substitute its own sounds. */
@Injectable({ providedIn: 'root' })
export class LineSounds {
  open(src: string, volume: number, answered?: (response: Response) => void): LineSound {
    return new LineSound(src, volume, answered);
  }
}
