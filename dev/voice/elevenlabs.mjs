// Talks to ElevenLabs. The key is read from a file outside the repository and is only ever
// sent in the request header: it is never printed, logged, or put in an error message.
import { readFileSync } from 'node:fs';
import { homedir } from 'node:os';
import { join } from 'node:path';

const BASE = 'https://api.elevenlabs.io';
const KEY_FILE = process.env.ELEVENLABS_KEY_FILE ?? join(homedir(), '.config', 'elevenlabs', 'key');

let key;
function headers(extra = {}) {
  key ??= readFileSync(KEY_FILE, 'utf8').trim();
  return { 'xi-api-key': key, ...extra };
}

async function fail(response, what) {
  const body = (await response.text()).slice(0, 500);
  throw new Error(`${what}: HTTP ${response.status} ${body}`);
}

export async function getJson(path) {
  const response = await fetch(BASE + path, { headers: headers() });
  if (!response.ok) await fail(response, `GET ${path}`);
  return response.json();
}

/** The audio of one line, as bytes in the asked format. */
export async function speak(text, { voiceId, modelId, format = 'mp3_44100_128', settings, seed }) {
  const path = `/v1/text-to-speech/${voiceId}?output_format=${format}`;
  const response = await fetch(BASE + path, {
    method: 'POST',
    headers: headers({ 'content-type': 'application/json' }),
    body: JSON.stringify({ text, model_id: modelId, voice_settings: settings, seed }),
  });
  if (!response.ok) await fail(response, `Speaking "${text.slice(0, 40)}"`);
  return Buffer.from(await response.arrayBuffer());
}
