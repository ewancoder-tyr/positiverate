import { Component, computed, input, output, signal } from '@angular/core';
import { VoiceLine } from '../api/contracts';
import { ListenLine } from './listen-line';

/** The groups a line's sound falls into on the voice page. */
export type VoiceGroup = 'course' | 'shared' | 'fallback' | 'none';

/** Which group a line is in: said by the voice as the course carries it, by the voice of the same name in another course, by fallback audio, or no audio. */
export function groupOf(line: VoiceLine): VoiceGroup {
  switch (line.source.kind) {
    case 'course': return 'course';
    case 'shared': return 'shared';
    case 'fallback':
    case 'other': return 'fallback';
    default: return 'none';
  }
}

/** A line and the mp3 chosen for it. */
export interface LineAudio {
  line: VoiceLine;
  audio: File;
}

const FILTERS: { id: VoiceGroup | 'all'; label: string }[] = [
  { id: 'all', label: 'All' },
  { id: 'none', label: 'No audio' },
  { id: 'course', label: 'This voice' },
  { id: 'shared', label: 'From another course' },
  { id: 'fallback', label: 'Fallback' },
];

/** Lines shown at first, and how many each Show more adds: a course says well over a thousand. */
const FIRST = 30;
const MORE = 200;

/** Changes nothing itself: the page does. */
@Component({
  selector: 'app-voice-lines',
  styleUrl: './voice-lines.scss',
  imports: [ListenLine],
  template: `
    <div class="tools">
      <div class="filter" role="group" aria-label="Which lines">
        @for (f of filters; track f.id) {
          <button type="button" [class.on]="filter() === f.id" [attr.aria-pressed]="filter() === f.id" (click)="show(f.id)">{{ f.label }}</button>
        }
      </div>
      <input type="search" placeholder="Find a line" aria-label="Find a line" [value]="query()" (input)="find($any($event.target).value)" />
    </div>

    @if (!matching().length) { <p class="muted">No line here.</p> }
    <ul class="lines">
      @for (line of shown(); track line.file) {
        <li class="line">
          <p class="words">
            {{ line.text }}
            <app-listen-line [text]="line.text" [course]="courseId()" [inVoice]="voiceId()" />
          </p>
          <p class="about muted small">
            <span class="source" [class.own]="line.source.kind === 'course'" [class.silent]="group(line) === 'none'">{{ sourceLabel(line) }}</span>
            @if (line.engine) { <span> · said in every course</span> }
          </p>
          <div class="acts">
            <input #file type="file" accept=".mp3,audio/mpeg" hidden (change)="chosen(line, file)" />
            <button type="button" class="act" [disabled]="disabled()" (click)="file.click()">{{ line.source.kind === 'course' ? 'Replace' : 'Add voice' }}</button>
            @if (line.source.kind === 'course') { <button type="button" class="act" [disabled]="disabled()" (click)="remove.emit(line)">Remove</button> }
          </div>
        </li>
      }
    </ul>
    @if (matching().length > shown().length) {
      <button type="button" class="act more" (click)="limit.set(limit() + more)">Show more ({{ matching().length - shown().length }} left)</button>
    }
  `,
})
export class VoiceLines {
  readonly lines = input.required<VoiceLine[]>();
  /** A line is played as this course sounds. */
  readonly courseId = input.required<string>();
  /** The voice the lines' sources are of, and the one a line is played in. Null when the course has none. */
  readonly voiceId = input<string | null>(null);
  /** True keeps the buttons that change something off. */
  readonly disabled = input(false);
  readonly add = output<LineAudio>();
  readonly remove = output<VoiceLine>();

  protected readonly filters = FILTERS;
  protected readonly more = MORE;
  protected readonly filter = signal<VoiceGroup | 'all'>('all');
  protected readonly query = signal('');
  protected readonly limit = signal(FIRST);
  protected readonly group = groupOf;

  protected readonly matching = computed(() => {
    const filter = this.filter();
    const query = this.query().trim().toLowerCase();
    return this.lines().filter((line) => (filter === 'all' || groupOf(line) === filter) && (!query || line.text.toLowerCase().includes(query)));
  });
  protected readonly shown = computed(() => this.matching().slice(0, this.limit()));

  protected show(filter: VoiceGroup | 'all'): void {
    this.filter.set(filter);
    this.limit.set(FIRST);
  }

  protected find(query: string): void {
    this.query.set(query);
    this.limit.set(FIRST);
  }

  protected chosen(line: VoiceLine, input: HTMLInputElement): void {
    const audio = input.files?.[0];
    // The same file can be chosen again after a refusal.
    input.value = '';
    if (audio) this.add.emit({ line, audio });
  }

  protected sourceLabel(line: VoiceLine): string {
    switch (line.source.kind) {
      case 'course': return 'This voice';
      case 'shared': return `This voice, from the course ${line.source.from}`;
      case 'fallback': return 'Fallback audio';
      case 'other': return `Fallback audio of the course ${line.source.from}`;
      case 'piper': return 'No audio: Piper says it when it is needed';
      default: return 'No audio: the browser’s own speech says it';
    }
  }
}
