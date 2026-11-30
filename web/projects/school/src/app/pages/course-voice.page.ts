import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { ApiService } from '../api.service';
import { CourseVoiceResponse, VoiceInfo, VoiceLine } from '../api/contracts';
import { Crumbs } from '../components/crumbs';
import { LoadingFlight } from '../components/loading-flight';
import { VoiceForScripts } from '../components/voice-for-scripts';
import { LineAudio, VoiceLines, groupOf } from '../components/voice-lines';
import { VoicePiper } from '../components/voice-piper';
import { WipMark } from '../components/wip-mark';
import { ControlService } from '../control.service';
import { CoursesService } from '../courses.service';
import { InstructorVoice } from '../instructor-voice.service';
import { RequestState } from '../request-state';

/** A voice's name is its folder's name. The server accepts only this. */
const VOICE_NAME = /^[a-z0-9-]{1,32}$/;

/**
 * The voices of one course. A course carries its voices as folders, and a line the chosen voice lacks is said by the fallback audio.
 * The page works on one voice at a time. A voice is begun by naming it and adding its first line.
 */
@Component({
  selector: 'app-course-voice',
  styleUrl: './course-voice.page.scss',
  imports: [Crumbs, LoadingFlight, VoiceLines, VoicePiper, VoiceForScripts, WipMark],
  template: `
    <app-crumbs [trail]="[{ label: 'Courses', link: '/courses' }, { label: voice()?.title ?? id() }, { label: 'Voice' }]" />
    @if (voice(); as v) {
      <header class="page-head">
        <h1>Voice of {{ v.title }}@if (unfinished()) { <app-wip-mark /> }</h1>
        <p class="lede">
          Every line the instructor says in this course. A course can have several voices; the one to hear is chosen on the course’s card on the Courses page. A line this course’s voice lacks is taken from the same voice of another course that says it.
          Voices are kept in the course’s folder, so they go with the course when you export it.
        </p>
      </header>

      <section class="panel voices">
        <h2>Voice</h2>
        @if (options().length) {
          <div class="pick" role="radiogroup" aria-label="The voice to add lines to">
            @for (option of options(); track option.id) {
              <label class="toggle">
                <input type="radio" name="edited-voice" [checked]="option.id === v.voice" (change)="work(option.id)" />
                {{ option.label }}@if (option.label !== option.id) { <span class="muted small mono"> {{ option.id }}</span> }
              </label>
            }
          </div>
        } @else {
          <p class="muted">This course has no voice yet: every line is said by the fallback audio. Name a voice to begin one.</p>
        }
        <form class="begin" (submit)="begin(name.value, $event); name.value = ''">
          <input #name type="text" placeholder="a-new-voice" aria-label="A new voice’s name" maxlength="32" autocapitalize="off" spellcheck="false" />
          <button type="submit" class="ghost" [disabled]="control.readOnly()">Begin a voice</button>
        </form>
        @if (nameProblem(); as p) { <p class="problem" role="alert">{{ p }}</p> }
        <p class="muted small">A voice’s name is its folder’s: lower-case letters, digits, and dashes. It is kept once it has its first line.</p>
      </section>

      <div class="stats ruled">
        <div><span class="eyebrow">Lines</span><b>{{ v.lines.length }}</b></div>
        <div><span class="eyebrow">This voice</span><b>{{ counts().course + counts().shared }}</b></div>
        <div><span class="eyebrow">Fallback only</span><b>{{ counts().fallback }}</b></div>
        <div><span class="eyebrow">No audio</span><b>{{ counts().none }}</b></div>
      </div>
      <p class="muted small note">
        A line the voice does not say is said by the fallback audio. A line with no audio at all is still said: by Piper where this computer has it, otherwise by the browser’s own speech.
        An update of the course keeps the lines you added, where the new version still says them and its own voice does not.
      </p>
      @if (request.error(); as e) { <p class="problem" role="alert">{{ e }}</p> }
      @if (said(); as s) { <p class="small" role="status">{{ s }}</p> }

      <app-voice-piper [courseId]="v.courseId" [piper]="v.piper" [silent]="counts().none" [disabled]="control.readOnly()" (made)="read()" (look)="read(true)" />
      <section class="panel">
        <h2>Lines@if (v.voice) { <span class="muted"> of the voice “{{ v.voice }}”</span> }</h2>
        <app-voice-lines [lines]="v.lines" [courseId]="v.courseId" [voiceId]="v.voice ?? null" [disabled]="control.readOnly() || request.busy() || !v.voice" (add)="add($event)" (remove)="remove($event)" />
      </section>

      <app-voice-for-scripts [voice]="v" />
      @if (v.writable) {
        <p class="muted small folder">The course’s voices, one folder each: <span class="mono path">{{ v.folder }}</span></p>
      } @else {
        <p class="muted small folder">This course is in a read-only folder. The first line you give a voice copies the course into your courses folder, and the copy is taught from then on.</p>
      }
    } @else if (missing()) {
      <p class="empty muted">Unable: no such course is installed.</p>
    } @else {
      <app-loading-flight label="Standby, reading the lines" />
    }
  `,
})
export class CourseVoicePage {
  readonly id = input.required<string>();

  private readonly api = inject(ApiService);
  private readonly instructor = inject(InstructorVoice);
  protected readonly control = inject(ControlService);
  private readonly courses = inject(CoursesService);
  protected readonly unfinished = computed(() => !!this.courses.all().find((c) => c.manifest.id === this.id())?.manifest.unfinished);
  protected readonly request = new RequestState();
  protected readonly voice = signal<CourseVoiceResponse | null>(null);
  protected readonly missing = signal(false);
  /** What was just done, in a sentence. */
  protected readonly said = signal<string | null>(null);

  protected readonly counts = computed(() => {
    const counts = { course: 0, shared: 0, fallback: 0, none: 0 };
    for (const line of this.voice()?.lines ?? []) counts[groupOf(line)]++;
    return counts;
  });

  constructor() {
    effect(() => {
      this.id();
      untracked(() => void this.read());
    });
  }

  /** Null until a voice is picked or begun here: the page then shows the voice chosen on this device, where the course has it. */
  private readonly working = signal<string | null>(null);
  protected readonly nameProblem = signal<string | null>(null);

  /** The course's voices, and the one just begun here that has no line yet. */
  protected readonly options = computed<VoiceInfo[]>(() => {
    const v = this.voice();
    if (!v) return [];

    return v.voice && !v.voices.some((o) => o.id === v.voice) ? [...v.voices, { id: v.voice, label: v.voice }] : v.voices;
  });

  /** find has the school look for Piper again. */
  protected async read(find = false): Promise<void> {
    try {
      const working = this.working();
      this.voice.set(await this.api.courseVoice(this.id(), working ?? this.instructor.voiceOf(this.id()), find, working !== null));
    } catch {
      if (!this.voice()) this.missing.set(true);
    }
  }

  protected async work(voiceId: string): Promise<void> {
    this.said.set(null);
    this.working.set(voiceId);
    await this.read();
  }

  /** The voice is in the course once it has a line. */
  protected async begin(typed: string, event: Event): Promise<void> {
    event.preventDefault();
    const name = typed.trim();
    if (!VOICE_NAME.test(name)) {
      this.nameProblem.set('A voice’s name is lower-case letters, digits, and dashes, at most 32 of them.');
      return;
    }

    this.nameProblem.set(null);
    await this.work(name);
  }

  protected async add({ line, audio }: LineAudio): Promise<void> {
    const voice = this.voice()?.voice;
    if (!voice) return;

    this.said.set(null);
    if (await this.request.run(() => this.api.addLineAudio(this.id(), voice, line.text, audio))) {
      this.working.set(voice);
      this.said.set(`Added: the voice “${voice}” now says “${line.text}” with your audio.`);
      await this.read();
    }
  }

  protected async remove(line: VoiceLine): Promise<void> {
    const voice = this.voice()?.voice;
    if (!voice) return;

    this.said.set(null);
    if (await this.request.run(() => this.api.removeLineAudio(this.id(), voice, line.text))) {
      this.said.set(`Removed: “${line.text}” is said by the fallback again.`);
      await this.read();
    }
  }
}
