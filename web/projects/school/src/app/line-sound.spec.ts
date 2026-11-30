import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { LineSound } from './line-sound';

describe('LineSound', () => {
  const made: FakeAudio[] = [];
  const urls: Blob[] = [];
  let revoked: string[] = [];
  let answer: () => Response;

  class FakeAudio {
    volume = 1;
    paused = false;
    onended: (() => void) | null = null;
    onerror: (() => void) | null = null;
    constructor(readonly src: string) {
      made.push(this);
    }
    play = () => Promise.resolve();
    pause = () => {
      this.paused = true;
    };
    removeAttribute = () => undefined;
  }

  beforeEach(() => {
    made.length = urls.length = 0;
    revoked = [];
    answer = () => new Response(Uint8Array.from([1, 2, 3]), { headers: { 'content-type': 'audio/mpeg', 'x-speech-source': 'course:us' } });
    vi.stubGlobal('Audio', FakeAudio);
    vi.stubGlobal('fetch', vi.fn(() => Promise.resolve(answer())));
    vi.spyOn(URL, 'createObjectURL').mockImplementation((blob) => `blob:${urls.push(blob as Blob)}`);
    vi.spyOn(URL, 'revokeObjectURL').mockImplementation((url) => void revoked.push(url));
  });

  afterEach(() => {
    vi.unstubAllGlobals();
    vi.restoreAllMocks();
  });

  it('asks the school for the line and plays what it answers, at the volume given', async () => {
    const answered: string[] = [];
    const sound = new LineSound('/api/speech?text=Ten.', 0.4, (response) => answered.push(response.headers.get('x-speech-source')!));
    const ended = vi.fn();
    sound.onended = ended;

    await sound.play();

    expect(fetch).toHaveBeenCalledWith('/api/speech?text=Ten.');
    expect(answered).toEqual(['course:us']);
    expect([made[0].src, made[0].volume, urls[0].size]).toEqual(['blob:1', 0.4, 3]);

    made[0].onended?.();
    expect(ended).toHaveBeenCalledOnce();
    expect(revoked).toEqual(['blob:1']);
  });

  it('fails when the school has no audio of the line, so that the browser can say it', async () => {
    answer = () => new Response(null, { status: 404 });

    await expect(new LineSound('/api/speech?text=Ten.', 1).play()).rejects.toThrow('no audio');
    expect(made).toHaveLength(0);
  });

  it('fails when what the school calls Opus is not', async () => {
    answer = () => new Response(Uint8Array.from([1, 2, 3]), { headers: { 'content-type': 'audio/ogg; codecs=opus' } });

    await expect(new LineSound('/api/speech?text=Ten.', 1).play()).rejects.toThrow();
    expect(made).toHaveLength(0);
  });

  it('hands on what the browser says when it will not play', async () => {
    vi.stubGlobal('Audio', class extends FakeAudio {
      override play = () => Promise.reject(Object.assign(new Error('not allowed'), { name: 'NotAllowedError' }));
    });

    await expect(new LineSound('/api/speech?text=Ten.', 1).play()).rejects.toMatchObject({ name: 'NotAllowedError' });
  });

  it('plays nothing when it was stopped before the audio came, and reports nothing once stopped', async () => {
    const early = new LineSound('/api/speech?text=Ten.', 1);
    const starting = early.play();
    early.stop();
    await starting;
    expect(made).toHaveLength(0);

    const sound = new LineSound('/api/speech?text=Ten.', 1);
    const ended = vi.fn();
    sound.onended = ended;
    await sound.play();
    const audio = made[0];
    const late = audio.onended;
    sound.stop();

    expect(audio.paused).toBe(true);
    expect(revoked).toEqual(['blob:1']);
    late?.();
    expect(ended).not.toHaveBeenCalled();
  });
});
