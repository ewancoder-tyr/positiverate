import { DOCUMENT } from '@angular/common';
import { Injectable, inject } from '@angular/core';

/** A line being said. After stop(), its end is not reported. */
export interface Spoken {
  stop(): void;
}

/**
 * The browser's own speech: the last resort for a line with no audio, so the instructor is never silent in flight.
 * It sounds different on every system, so everything else is tried first.
 * Each window (the overlay, the in-flight view) speaks with its own.
 */
@Injectable({ providedIn: 'root' })
export class BrowserSpeech {
  private readonly page = inject(DOCUMENT).defaultView;

  get available(): boolean {
    return !!this.page && 'speechSynthesis' in this.page && 'SpeechSynthesisUtterance' in this.page;
  }

  /**
   * done is called once, when the line has ended or could not be said, and never after stop().
   * @param volume From 0 to 1.
   */
  say(text: string, volume: number, done: () => void): Spoken {
    if (!this.available) {
      done();
      return { stop: () => undefined };
    }

    const synthesis = this.page!.speechSynthesis;
    const utterance = new this.page!.SpeechSynthesisUtterance(text);
    utterance.lang = 'en-US';
    utterance.volume = volume;
    let over = false;
    const end = () => {
      if (over) return;
      over = true;
      done();
    };
    utterance.onend = end;
    utterance.onerror = end;
    synthesis.speak(utterance);
    return {
      stop: () => {
        if (over) return;
        over = true;
        // Only this service speaks through the browser, so whatever is being said is this line.
        synthesis.cancel();
      },
    };
  }
}
