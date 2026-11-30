// Speaks one real prompt in several voices, to choose one by ear.
//   node samples.mjs <outDir> [modelId]
// Writes <outDir>/<set>/<voice>.mp3.
import { mkdirSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { speak } from './elevenlabs.mjs';

const LINE = 'Final. Seventy knots, flaps thirty, on the centerline, on the PAPI.';

const SETS = {
  'us-male': {
    brian: 'nPczCjzI2devNBz1zQrb',
    eric: 'cjVigY5qzO86Huf0OWal',
    chris: 'iP95p4xoKVk53GoZ742B',
    will: 'bIHbv24MWmeRgasZH58o',
  },
  'uk-female': {
    lily: 'pFZP5JQG7iQjIQuC4Bku',
    charlotte: 'XB0fDUnXU5powFXDhCwa',
    dorothy: 'ThT5KcBeYPX3keUQqHPh',
  },
};

const [outDir, modelId = 'eleven_multilingual_v2'] = process.argv.slice(2);
if (!outDir) throw new Error('Usage: node samples.mjs <outDir> [modelId]');

for (const [set, voices] of Object.entries(SETS)) {
  mkdirSync(join(outDir, set), { recursive: true });
  for (const [name, voiceId] of Object.entries(voices)) {
    try {
      writeFileSync(join(outDir, set, `${name}.mp3`), await speak(LINE, { voiceId, modelId }));
      console.log(`${set} ${name}: done`);
    } catch (error) {
      console.log(`${set} ${name}: ${error.message}`);
    }
  }
}
