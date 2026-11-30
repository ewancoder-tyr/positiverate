/**
 * Opus audio, played without the browser knowing Opus. The instructor's lines ship as Opus in Ogg files, far smaller than mp3
 * for speech, which not every browser plays. So the page parses the Ogg file, decodes the Opus with a WebAssembly decoder
 * (the same on every browser), and hands the browser a WAV.
 */

export interface OggOpus {
  channels: number;
  /** Samples at 48 kHz the decoder gives first that are not part of the sound. */
  preSkip: number;
  /** How many samples at 48 kHz the sound is, after the skipped ones. */
  samples: number;
  /** The Opus packets, in order. */
  frames: Uint8Array[];
}

const SAMPLE_RATE = 48000;
const OGG_PAGE = 0x4f676753; // "OggS"
const PAGE_HEAD = 27;
const HEAD = 'OpusHead';
const TAGS = 'OpusTags';

const text = (bytes: Uint8Array, length: number) => String.fromCharCode(...bytes.subarray(0, length));

function joined(parts: Uint8Array[]): Uint8Array {
  if (parts.length === 1) return parts[0];
  const whole = new Uint8Array(parts.reduce((sum, part) => sum + part.length, 0));
  let at = 0;
  for (const part of parts) {
    whole.set(part, at);
    at += part.length;
  }
  return whole;
}

/**
 * An Ogg file is pages. A page lists the sizes of its segments, and a packet is the segments up to the first one
 * shorter than 255 bytes, which may lie on the next page.
 * @throws When the bytes are not Opus in Ogg.
 */
export function readOggOpus(bytes: Uint8Array): OggOpus {
  const view = new DataView(bytes.buffer, bytes.byteOffset, bytes.byteLength);
  const packets: Uint8Array[] = [];
  let parts: Uint8Array[] = [];
  let last = 0n;
  let at = 0;
  while (at + PAGE_HEAD <= bytes.length) {
    if (view.getUint32(at) !== OGG_PAGE) throw new Error('Not an Ogg file.');
    // Where the sound stands at the end of the page, counted in samples; a page that ends no packet has none (-1).
    const position = view.getBigInt64(at + 6, true);
    if (position >= 0n) last = position;
    const segments = bytes[at + 26];
    let data = at + PAGE_HEAD + segments;
    const sizes = bytes.subarray(at + PAGE_HEAD, data);
    if (data + sizes.reduce((sum, size) => sum + size, 0) > bytes.length) throw new Error('The Ogg file is cut short.');
    for (const size of sizes) {
      parts.push(bytes.subarray(data, data + size));
      data += size;
      if (size < 255) {
        packets.push(joined(parts));
        parts = [];
      }
    }
    at = data;
  }

  const head = packets[0];
  if (!head || head.length < 19 || text(head, HEAD.length) !== HEAD) throw new Error('Not Opus in an Ogg file.');
  const channels = head[9];
  // One or two channels in one stream (mapping family 0): what speech is. Anything else is not a line of the school's.
  if (head[18] !== 0 || channels < 1 || channels > 2) throw new Error('Opus with more than two channels is not played.');
  const preSkip = head[10] | (head[11] << 8);
  const frames = packets.slice(1).filter((packet, i) => !(i === 0 && text(packet, TAGS.length) === TAGS));
  return { channels, preSkip, samples: Math.max(0, Number(last) - preSkip), frames };
}

/** 16-bit PCM, which every browser plays. */
export function wav(channels: Float32Array[], sampleRate: number): Blob {
  const count = channels[0]?.length ?? 0;
  const bytesPerFrame = channels.length * 2;
  const buffer = new ArrayBuffer(44 + count * bytesPerFrame);
  const view = new DataView(buffer);
  const write = (at: number, word: string) => [...word].forEach((letter, i) => view.setUint8(at + i, letter.charCodeAt(0)));
  write(0, 'RIFF');
  view.setUint32(4, 36 + count * bytesPerFrame, true);
  write(8, 'WAVE');
  write(12, 'fmt ');
  view.setUint32(16, 16, true);
  view.setUint16(20, 1, true); // PCM
  view.setUint16(22, channels.length, true);
  view.setUint32(24, sampleRate, true);
  view.setUint32(28, sampleRate * bytesPerFrame, true);
  view.setUint16(32, bytesPerFrame, true);
  view.setUint16(34, 16, true);
  write(36, 'data');
  view.setUint32(40, count * bytesPerFrame, true);
  let at = 44;
  for (let i = 0; i < count; i++) {
    for (const channel of channels) {
      const sample = Math.max(-1, Math.min(1, channel[i]));
      view.setInt16(at, Math.round(sample * 32767), true);
      at += 2;
    }
  }
  return new Blob([buffer], { type: 'audio/wav' });
}

/**
 * The decoder is loaded when the first Opus line is heard.
 * @throws When the bytes are not Opus in Ogg, or hold nothing that decodes.
 */
export async function opusToWav(bytes: Uint8Array): Promise<Blob> {
  const opus = readOggOpus(bytes);
  const { OpusDecoder } = await import('opus-decoder');
  const decoder = new OpusDecoder({ channels: opus.channels, preSkip: opus.preSkip });
  await decoder.ready;
  try {
    const decoded = decoder.decodeFrames(opus.frames);
    if (decoded.samplesDecoded === 0) throw new Error('The Opus file holds no sound.');
    // The last packet is padded to a whole frame: the file says where the sound ends.
    const length = opus.samples > 0 ? Math.min(opus.samples, decoded.samplesDecoded) : decoded.samplesDecoded;
    return wav(decoded.channelData.map((channel) => channel.subarray(0, length)), SAMPLE_RATE);
  } finally {
    decoder.free();
  }
}

/** By the Content-Type the school sends. */
export const isOpus = (response: Response) => /^audio\/ogg/i.test(response.headers.get('content-type') ?? '');

/** Opus decoded into a WAV, anything else as it is. */
export async function playable(response: Response): Promise<Blob> {
  return isOpus(response) ? opusToWav(new Uint8Array(await response.arrayBuffer())) : response.blob();
}
