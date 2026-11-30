---
paths:
  - "src/PositiveRate.Server/Speech/**"
  - "src/PositiveRate.Courses/LineAudio.cs"
  - "src/PositiveRate.Courses/PiperSpeaker.cs"
  - "src/PositiveRate.Courses/CourseVoice*.cs"
  - "dev/voice/**"
  - "voice/**"
---

# The instructor's voice

Audio is not in git (`.gitignore`): Piper's is made again, and the recorded voices are downloaded from the catalog. How to get audio into a checkout: `docs/voices.md`.

## Where a line's sound comes from

A course carries its voices, one folder each under `voice/`, and the student chooses one per course. `SpeechService` holds the one order for a line:

1. the chosen voice in this course;
2. the voice of the same name in another installed course that says the same words;
3. fallback audio: the course's `voice-fallback/`, the school's fallback pack, another course's fallback;
4. Piper, now, where the computer has one;
5. nothing: the page says it with the browser's speech.

- **A line the chosen voice lacks is the fallback's, never another voice's.**
- **Piper is only a fallback.** Its audio goes into `voice-fallback/`, never into a `voice/<id>/` folder, so a recording made later is heard first.
- The school has no recorded voice of its own. `voice/us` and `voice/uk` at the root only say which ElevenLabs voice each is.
- Every step before Piper is a look at the disk and must stay that cheap: prompts fire in flight.

## Safety

- A voice id comes from a request and becomes a folder: check it with `CourseVoices.IsId` before any path is made of it.
- Only a file named by a line the course says is ever written or served (`CourseLines` is the one definition of what a voice may say).
- Never build a line's path by hand: `LineAudio.Find(folder, name)`. A line is one file, mp3 or Opus.
- A course folder is written only inside `CourseFolderGate`.
- A voice archive is a stranger's: plain names only, `pack.json` and audio named by a line the course says, within a line's size.

## Recording with ElevenLabs

- **Never record audio unless asked. It costs money.** After rewording a recorded line, leave the recording alone; Piper speaks the new wording until a recording is asked for.
- **Never print the ElevenLabs key or put it in the repository.** It is read only by `dev/voice/elevenlabs.mjs` from `~/.config/elevenlabs/key`.
- The default voice (`us`) is recorded first: whatever another voice has, it has too (`OurCourseTests`).
- A line several courses say is recorded once and copied.

## After changing a spoken line

A new or reworded prompt, or a changed value in `variables.json`, leaves lines without audio. Restart the school, then:

```
node dev/voice/piper-pack.mjs tools/release-cache/voice-piper
```
