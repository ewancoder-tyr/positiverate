# The instructor's voice

Audio is not kept in git. A fresh checkout speaks with the browser's own speech, which works everywhere and sounds different on every system.

## Where a line's sound comes from

A course carries its voices, one folder each under its `voice/` folder (`courses/<course>/voice/us/`, `.../uk/`, or any plain name), with one audio file per line. The student chooses a voice for each course on the Courses page. For a line, the school looks in this order:

1. the chosen voice in this course;
2. the voice of the same name in another installed course that says the same words;
3. fallback audio: the course's `voice-fallback/` folder, the school's own fallback pack, another course's fallback;
4. Piper, on the spot, where the computer has one;
5. nothing, and the page says the line with the browser's speech.

A line the chosen voice lacks is never taken from another voice.

## Getting a better voice in a checkout

**Piper.** Put the [Piper](https://github.com/rhasspy/piper) binary in `tools/piper/` and a voice at `tools/piper/voice.onnx` with its `.onnx.json` (the releases use `en_US-ryan-medium`). A Piper installed on the system (`piper-tts` or `piper`, with `lame` or `ffmpeg`) is found too; `Speech:PiperPath`, `Speech:VoicePath`, and `Speech:EncoderPath` in `appsettings.json` name them otherwise. The school then speaks any line on first use. To make them all ahead of time, with the school running:

```
node dev/voice/piper-pack.mjs tools/release-cache/voice-piper
```

Run it again after adding or rewording a prompt, or after changing a value in a course's `variables.json`.

**The recorded voices.** Chris (`us`) and Charlotte (`uk`) are synthetic voices from [ElevenLabs](https://elevenlabs.io). They come with a release and with the courses in the catalog. Copy a voice folder from an installed release into `courses/<course>/voice/` to hear it in a checkout.

## The naming rule

A line's file is the first 32 hex digits, in upper case, of the SHA-256 of its text as UTF-8, plus `.mp3` (or `.opus`). The text must match to the letter, with no line break at the end. `Not passed. Once more.` is `8FD63E6B4336409D1396A063BE2EF8A6.mp3`:

```
printf '%s' 'Not passed. Once more.' | sha256sum | cut -c1-32 | tr a-f A-F
```

## Voicing a course

Any course can be given a voice, by its author or by a student. "Add voice" on a course's card opens its voice page (`/courses/<id>/voice`), which offers three ways:

- **Your own recording, line by line.** Choose an mp3 for a line (at most 2 MB).
- **Piper on your own computer.** "Voice the missing lines with Piper" fills the course's `voice-fallback/` folder. A Piper voice has its own licence, which is yours to check before sharing the course.
- **A script or an AI assistant.** `GET /api/courses/<id>/voice?voice=<name>&exact=true` lists every line with its `text`, the `file` name of its audio without the extension, and where its sound comes from now. Make an mp3 of each text and save it as `<file>.mp3` in the voice's folder, or send it: `PUT /api/courses/<id>/voice/line?voice=<name>&text=<the text, URL-encoded>` with the mp3 as the body. The page has these instructions ready to copy.

A `pack.json` in a voice's folder may name it for people: `{ "label": "My voice" }`.

## Recording with ElevenLabs

`dev/voice/generate.mjs` records lines into the courses that say them. It needs an API key in `~/.config/elevenlabs/key` and the school running, records only lines that have no audio yet, and records a line several courses share once. `voice/us/pack.json` and `voice/uk/pack.json` at the repository root say which ElevenLabs voice each is; nothing is played from there. `--dry` shows what a run would record and what it would cost.

## How audio is shipped

Everything the school and its tools make is mp3. For a download and for a catalog archive it is turned into Opus at 16 kbit/s, about a third of the size, which the pages decode themselves so no browser needs to play Opus natively.

A published course comes with one voice, named by `defaultVoice` in its manifest. Every other voice is an archive of its own in the catalog, with one sample line left in the course so the Courses page can let a student listen before downloading.
