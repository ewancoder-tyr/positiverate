import { DOCUMENT } from '@angular/common';
import { Component, computed, inject, input, signal } from '@angular/core';
import { ApiService } from '../api.service';
import { CourseVoiceResponse } from '../api/contracts';

/** Instructions written to be copied whole and given to a script or an AI assistant, which then makes the missing audio with the person's own speech service. */
@Component({
  selector: 'app-voice-for-scripts',
  styleUrl: './voice-for-scripts.scss',
  template: `
    <section class="panel scripts">
      <h2>For scripts and assistants</h2>
      <p class="muted small">
        A program can voice this course too: your own script, or an AI assistant you give these instructions to, with a speech service and your own key for it.
        @if (voice().writable) { A file put in the folder is heard at once. }
      </p>
      <pre class="brief" tabindex="0">{{ brief() }}</pre>
      <button type="button" class="ghost" (click)="copy()">{{ copied() ? 'Copied' : 'Copy the instructions' }}</button>
    </section>
  `,
})
export class VoiceForScripts {
  readonly voice = input.required<CourseVoiceResponse>();

  private readonly api = inject(ApiService);
  private readonly page = inject(DOCUMENT).defaultView;
  protected readonly copied = signal(false);

  protected readonly brief = computed(() => {
    const voice = this.voice();
    const lines = `${this.page?.location.origin ?? ''}${this.api.courseVoiceUrl(voice.courseId)}`;
    const name = voice.voice ?? '<the voice’s name>';
    return [
      `Make the audio of the lines of the course "${voice.title}" (${voice.courseId}) of my Positive Rate flight school.`,
      '',
      `A course has voices, each a folder named by the voice (lower-case letters, digits, dashes). This is about the voice "${name}".`,
      '',
      `1. Read the lines: GET ${lines}?voice=${name}&exact=true`,
      '   It answers JSON. Every entry of "lines" is one line: "text" is the exact text to say, "file" is the name of its audio file without .mp3,',
      '   and "source.kind" says where its sound comes from in that voice: "course" means the voice says it,',
      '   "shared" means another course\'s voice of the same name does, "fallback" or "other" means only the synthetic fallback does,',
      '   "none" or "piper" means it has no audio at all. Make audio for every line that is not "course" or "shared", unless I ask for others.',
      ...(voice.writable
        ? [
            '2. For each, make an mp3 of the "text" and save it as <file>.mp3 in the voice’s folder (make it if it is not there):',
            `   ${voice.folder}/${name}`,
            `   Or, without the folder, send it to the school: PUT ${lines}/line?voice=${name}&text=<the text, URL-encoded>, the mp3 as the body.`,
          ]
        : [
            '2. For each, make an mp3 of the "text" and send it to the school: PUT ' + `${lines}/line?voice=${name}&text=<the text, URL-encoded>, the mp3 as the body.`,
            '   The course\'s folder is read-only, so files can\'t be put into it.',
          ]),
      `3. The naming rule, to check a name: ${voice.rule}`,
      `4. One file is at most ${Math.round(voice.maxBytes / (1024 * 1024))} MB, and must be a real mp3. Nothing else belongs in the folder, except a file pack.json that may name the voice for people: { "label": "My voice" }.`,
      '5. Read the lines again when done: every line you made must now say "course".',
    ].join('\n');
  });

  protected async copy(): Promise<void> {
    try {
      await this.page?.navigator.clipboard.writeText(this.brief());
      this.copied.set(true);
    } catch {
      // No clipboard on a page that is not served over https or localhost: the text is there to select.
    }
  }
}
