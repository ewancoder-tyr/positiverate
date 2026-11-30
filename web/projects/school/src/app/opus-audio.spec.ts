import { describe, expect, it } from 'vitest';
import { isOpus, opusToWav, playable, readOggOpus, wav } from './opus-audio';

/** 0.6 s of a recorded line, as a release carries it: Opus at 16 kbit/s in an Ogg file, made by ffmpeg. */
const LINE = Uint8Array.from(atob(
  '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'), (letter) => letter.charCodeAt(0));
/** How long the reference decoder (libopus) makes it, in samples at 48 kHz, and its loudest sample. */
const SAMPLES = 28800;
const PEAK = 0.4258;

describe('Opus audio', () => {
  it('reads the packets of an Ogg file, and where the sound begins and ends', () => {
    const opus = readOggOpus(LINE);

    expect([opus.channels, opus.preSkip, opus.samples]).toEqual([1, 312, SAMPLES]);
    // Frames of 20 ms, the last one padded.
    expect(opus.frames).toHaveLength(Math.ceil((SAMPLES + 312) / 960));
    expect(opus.frames.every((frame) => frame.length > 0)).toBe(true);
  });

  it('puts a packet together that lies across segments and pages', () => {
    const page = (segments: number[], data: number[], position: number) =>
      [0x4f, 0x67, 0x67, 0x53, 0, 0, position, 0, 0, 0, 0, 0, 0, 0, ...new Array<number>(12).fill(0), segments.length, ...segments, ...data];
    const head = [...'OpusHead'].map((letter) => letter.charCodeAt(0)).concat([1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
    const long = new Array<number>(300).fill(7);
    const file = Uint8Array.from([
      ...page([19], head, 0),
      // 255 bytes of the packet end this page (no packet ends here, so no position), the other 45 open the next.
      ...[0x4f, 0x67, 0x67, 0x53, 0, 0, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, 0xff, ...new Array<number>(12).fill(0), 1, 255, ...long.slice(0, 255)],
      ...page([45, 2], [...long.slice(255), 9, 9], 100),
    ]);

    const opus = readOggOpus(file);

    expect(opus.frames.map((frame) => frame.length)).toEqual([300, 2]);
    expect(opus.samples).toBe(100);
  });

  it('refuses what is not Opus in Ogg', () => {
    expect(() => readOggOpus(Uint8Array.from([0xff, 0xfb, 0x90, 0, ...new Array<number>(40).fill(0)]))).toThrow('Not an Ogg file');
    expect(() => readOggOpus(new Uint8Array(0))).toThrow('Not Opus');
    expect(() => readOggOpus(LINE.subarray(0, 40))).toThrow('cut short');
  });

  it('decodes a line into a WAV of the length and loudness the reference decoder gives', async () => {
    const sound = await opusToWav(LINE);
    const view = new DataView(await sound.arrayBuffer());

    expect(sound.type).toBe('audio/wav');
    expect(String.fromCharCode(view.getUint8(0), view.getUint8(1), view.getUint8(2), view.getUint8(3))).toBe('RIFF');
    expect([view.getUint16(22, true), view.getUint32(24, true), view.getUint16(34, true)]).toEqual([1, 48000, 16]);
    expect(view.getUint32(40, true)).toBe(SAMPLES * 2);
    expect(view.byteLength).toBe(44 + SAMPLES * 2);
    let peak = 0;
    for (let at = 44; at < view.byteLength; at += 2) peak = Math.max(peak, Math.abs(view.getInt16(at, true)) / 32767);
    expect(peak).toBeCloseTo(PEAK, 3);
  });

  it('writes a WAV of both channels, sample by sample, and keeps a sample that is too loud within range', async () => {
    const view = new DataView(await wav([Float32Array.from([0, 1, -2]), Float32Array.from([0.5, -1, 2])], 8000).arrayBuffer());

    expect([view.getUint16(22, true), view.getUint32(24, true), view.getUint32(28, true), view.getUint16(32, true)]).toEqual([2, 8000, 32000, 4]);
    expect([0, 1, 2, 3, 4, 5].map((i) => view.getInt16(44 + i * 2, true))).toEqual([0, 16384, 32767, -32767, -32767, 32767]);
  });

  it('decodes only what the school says is Opus, and hands anything else on as it is', async () => {
    const mp3 = new Response(Uint8Array.from([1, 2, 3]), { headers: { 'content-type': 'audio/mpeg' } });
    const opus = new Response(LINE, { headers: { 'content-type': 'audio/ogg; codecs=opus' } });

    expect([isOpus(mp3), isOpus(opus)]).toEqual([false, true]);
    expect((await playable(mp3)).size).toBe(3);
    expect((await playable(opus)).type).toBe('audio/wav');
  });
});
