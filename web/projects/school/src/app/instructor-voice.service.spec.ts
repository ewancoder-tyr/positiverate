import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiService } from './api.service';
import { BrowserSpeech } from './browser-speech.service';
import { InstructorVoice } from './instructor-voice.service';
import { LineSound, LineSounds } from './line-sound';

describe('InstructorVoice', () => {
  let voice: InstructorVoice;

  beforeEach(() => {
    localStorage.clear();
    TestBed.resetTestingModule();
    voice = TestBed.inject(InstructorVoice);
    voice.setEnabled(false); // Text only: no audio in tests.
  });

  it('treats what was said before the page opened as history', () => {
    voice.hear('flight', [{ number: 1, text: 'Earlier.', press: 0 }]);
    expect(voice.latest()).toBeNull();
  });

  it('shows each new prompt once, and the latest stays on show', () => {
    voice.hear('flight', []);
    voice.hear('flight', [{ number: 1, text: 'Establish level.', press: 0 }]);
    expect(voice.latest()).toBe('Establish level.');

    voice.hear('flight', [{ number: 1, text: 'Establish level.', press: 0 }, { number: 2, text: 'Hold it.', press: 0 }]);
    expect(voice.latest()).toBe('Hold it.');

    voice.latest.set(null);
    voice.hear('flight', [{ number: 1, text: 'Establish level.', press: 0 }, { number: 2, text: 'Hold it.', press: 0 }]);
    expect(voice.latest()).toBeNull();
  });

  it('starts over on a new flight, where prompt numbers begin again', () => {
    voice.hear('first', [{ number: 5, text: 'Old.', press: 0 }]);
    voice.hear('second', []);
    voice.hear('second', [{ number: 1, text: 'New flight.', press: 0 }]);
    expect(voice.latest()).toBe('New flight.');
  });

  describe('speaking', () => {
    const started: FakeAudio[] = [];

    class FakeAudio {
      paused = false;
      onended: (() => void) | null = null;
      onerror: (() => void) | null = null;
      constructor(readonly src: string, readonly volume: number) {
        started.push(this);
      }
      play = () => Promise.resolve();
      stop = () => {
        this.paused = true;
      };
    }
    let Sound: typeof FakeAudio = FakeAudio;

    beforeEach(() => {
      started.length = 0;
      Sound = FakeAudio;
      vi.spyOn(TestBed.inject(LineSounds), 'open').mockImplementation((src, volume) => new Sound(src, volume) as unknown as LineSound);
      voice.setEnabled(true);
      voice.hear('flight', [], 0);
    });

    afterEach(() => vi.restoreAllMocks());

    it('says only the newest line when several steps pass at once', () => {
      voice.hear('flight', [{ number: 1, text: 'One.', press: 0 }, { number: 2, text: 'Two.', press: 0 }], 0);
      expect(started).toHaveLength(1);
      expect(started[0].src).toContain('Two');

      started[0].onended?.();
      expect(started).toHaveLength(1);
    });

    it("hears how a try went to its end, score first, before the next try's first call", () => {
      voice.hear('flight', [{ number: 1, text: 'Roll out.', press: 0 }, { number: 2, text: 'Eighty.', press: 0, inFull: true }, { number: 3, text: 'Passed.', press: 0, inFull: true }], 0);
      expect(started.map((a) => a.src)).toEqual([expect.stringContaining('Eighty')]);

      voice.hear('flight', [{ number: 4, text: 'Establish level.', press: 0 }], 0);
      expect(started[0].paused).toBe(false);
      expect(started).toHaveLength(1);

      started[0].onended?.();
      expect(started[1].src).toContain('Passed');
      started[1].onended?.();
      expect(started[2].src).toContain('Establish');
    });

    it('drops a result still to be heard when the student presses something', () => {
      voice.hear('flight', [{ number: 1, text: 'Eighty.', press: 0, inFull: true }, { number: 2, text: 'Passed.', press: 0, inFull: true }], 0);
      voice.hear('flight', [], 1);
      expect(started[0].paused).toBe(true);
      expect(started).toHaveLength(1);
    });

    it('never cuts off an instruction with a cue: the cue waits for it to end', () => {
      voice.hear('flight', [{ number: 1, text: 'Flaps twenty, at once.', press: 0 }], 0);
      voice.hear('flight', [{ number: 1, text: 'Flaps twenty, at once.', press: 0 }, { number: 2, text: 'Airspeed. You are slow.', press: 0, cue: true }], 0);
      expect(started).toHaveLength(1);
      expect(started[0].paused).toBe(false);

      started[0].onended?.();
      expect(started[1].src).toContain('Airspeed');
    });

    it('drops a cue when an instruction is still to be said, and cuts a cue off with an instruction', () => {
      voice.hear('flight', [{ number: 1, text: 'Eighty.', press: 0, inFull: true }, { number: 2, text: 'Establish level.', press: 0 }], 0);
      voice.hear('flight', [{ number: 3, text: 'Altitude. You are low.', press: 0, cue: true }], 0);
      started[0].onended?.();
      expect(started[1].src).toContain('Establish');

      voice.hear('flight', [{ number: 4, text: 'Altitude. You are low.', press: 0, cue: true }], 0);
      started[1].onended?.();
      expect(started[2].src).toContain('Altitude');
      voice.hear('flight', [{ number: 5, text: 'Hold it.', press: 0 }], 0);
      expect(started[2].paused).toBe(true);
      expect(started[3].src).toContain('Hold');
    });

    it("cuts off a line when the next step's line arrives", () => {
      voice.hear('flight', [{ number: 1, text: 'One.', press: 0 }], 0);
      voice.hear('flight', [{ number: 1, text: 'One.', press: 0 }, { number: 2, text: 'Two.', press: 0 }], 0);

      expect(started[0].paused).toBe(true);
      expect(started[1].src).toContain('Two');
    });

    it('asks for the audio of the course being flown, and of the course on show when none was named', () => {
      TestBed.inject(ApiService).courseId = 'on-show';
      voice.hear('flight', [{ number: 1, text: 'One.', press: 0 }], 0);
      expect(started[0].src).toContain('&course=on-show');

      // A recording of another course, started on another device: its lines are that course's.
      voice.hear('flight', [{ number: 2, text: 'Two.', press: 0 }], 0, 'flown');
      expect(started[1].src).toContain('&course=flown');
      // The verdict that follows the recording's end still belongs to it.
      voice.hear('flight', [{ number: 3, text: 'Three.', press: 0 }], 0);
      expect(started[2].src).toContain('&course=flown');
    });

    describe('with no audio for a line', () => {
      const said: { text: string; volume: number; done: () => void; stopped: boolean }[] = [];

      beforeEach(() => {
        said.length = 0;
        vi.spyOn(TestBed.inject(BrowserSpeech), 'say').mockImplementation((text, volume, done) => {
          const line = { text, volume, done, stopped: false };
          said.push(line);
          return { stop: () => (line.stopped = true) };
        });
      });

      it('has the browser say it, and goes on to the next line when it has', () => {
        voice.setVolume(40);
        voice.hear('flight', [{ number: 1, text: 'Eighty.', press: 0, inFull: true }, { number: 2, text: 'Passed.', press: 0, inFull: true }], 0);
        started[0].onerror?.();

        expect(said.map((line) => [line.text, line.volume])).toEqual([['Eighty.', 0.4]]);
        expect(started).toHaveLength(1);

        said[0].done();
        expect(started[1].src).toContain('Passed');
      });

      it('says it once, whichever way the browser reports the missing audio', async () => {
        const failing = started.length;
        Sound = (class extends FakeAudio {
          override play = () => Promise.reject(Object.assign(new Error('no source'), { name: 'NotSupportedError' }));
        });
        voice.hear('flight', [{ number: 1, text: 'One.', press: 0 }], 0);
        started[failing].onerror?.();
        await Promise.resolve();
        await Promise.resolve();

        expect(said.map((line) => line.text)).toEqual(['One.']);
      });

      it('stays silent when the browser lets the page play nothing yet', async () => {
        Sound = (class extends FakeAudio {
          override play = () => Promise.reject(Object.assign(new Error('not allowed'), { name: 'NotAllowedError' }));
        });
        voice.hear('flight', [{ number: 1, text: 'One.', press: 0 }], 0);
        await Promise.resolve();
        await Promise.resolve();

        expect(said).toHaveLength(0);
      });

      it("cuts the browser's speech off as it cuts audio off", () => {
        voice.hear('flight', [{ number: 1, text: 'One.', press: 0 }], 0);
        started[0].onerror?.();
        voice.hear('flight', [{ number: 2, text: 'Two.', press: 0 }], 0);

        expect(said[0].stopped).toBe(true);
        expect(started[1].src).toContain('Two');
        // The line that was cut off reports nothing more.
        said[0].done();
        expect(started).toHaveLength(2);
      });
    });

    it('cuts off the line playing and drops the ones waiting when the student presses something', () => {
      voice.hear('flight', [{ number: 1, text: 'Practice.', press: 0 }, { number: 2, text: 'More practice.', press: 0 }], 0);
      voice.hear('flight', [{ number: 3, text: 'Graded now.', press: 1 }], 1);

      expect(started[0].paused).toBe(true);
      expect(started).toHaveLength(2);
      expect(started[1].src).toContain('Graded');

      started[0].onended?.(); // A late event from the cut line starts nothing.
      started[1].onended?.();
      expect(started).toHaveLength(2);
    });
  });
});
