import { DOCUMENT } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { BrowserSpeech } from './browser-speech.service';

/** A stand-in for a window that can speak: it keeps what it was asked to say. */
function speakingWindow() {
  const spoken: { text: string; lang: string; volume: number; onend?: () => void; onerror?: () => void }[] = [];
  const cancel = vi.fn();
  class Utterance {
    lang = '';
    volume = 1;
    onend?: () => void;
    onerror?: () => void;
    constructor(readonly text: string) {}
  }
  return { spoken, cancel, view: { speechSynthesis: { speak: (u: Utterance) => spoken.push(u), cancel }, SpeechSynthesisUtterance: Utterance } };
}

function speech(view: object | null): BrowserSpeech {
  TestBed.configureTestingModule({ providers: [{ provide: DOCUMENT, useValue: { defaultView: view } }] });
  return TestBed.inject(BrowserSpeech);
}

describe('BrowserSpeech', () => {
  it('says a line in English at the volume asked for, and reports its end once', () => {
    const page = speakingWindow();
    const done = vi.fn();

    speech(page.view).say('Rotate.', 0.3, done);

    expect(page.spoken.map((u) => [u.text, u.lang, u.volume])).toEqual([['Rotate.', 'en-US', 0.3]]);
    page.spoken[0].onend?.();
    page.spoken[0].onerror?.();
    expect(done).toHaveBeenCalledTimes(1);
  });

  it('stops a line without reporting its end', () => {
    const page = speakingWindow();
    const done = vi.fn();

    speech(page.view).say('Rotate.', 1, done).stop();
    page.spoken[0].onend?.();

    expect(page.cancel).toHaveBeenCalledTimes(1);
    expect(done).not.toHaveBeenCalled();
  });

  it('reports the end at once in a browser that cannot speak', () => {
    const done = vi.fn();
    const silent = speech({});

    expect(silent.available).toBe(false);
    silent.say('Rotate.', 1, done).stop();

    expect(done).toHaveBeenCalledTimes(1);
  });
});
