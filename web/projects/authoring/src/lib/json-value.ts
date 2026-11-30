import { Component, ElementRef, booleanAttribute, computed, effect, input, output, signal, untracked, viewChild } from '@angular/core';
import { newLineAt, paintJson } from './json-paint';
import { Json } from './shape-values';

/** A JSON editor that colors the text, indents new lines, and says where the text stops being JSON. Emits each time the text parses. */
@Component({
  selector: 'app-json-value',
  styleUrl: './json-value.scss',
  template: `
    <div class="editor" [class.bad]="!!problem()" [class.tall]="tall()">
      <pre class="mono" aria-hidden="true">@for (t of tokens(); track $index) {<span [class]="t.kind">{{ t.text }}</span>}<span> </span></pre>
      <textarea #area class="mono" spellcheck="false" wrap="off" autocapitalize="off" autocomplete="off" [attr.aria-label]="label() || 'JSON'" [attr.aria-invalid]="!!problem()" [value]="text()" (input)="typed(area.value)" (keydown)="key($event, area)" (blur)="settle()"></textarea>
    </div>
    @if (problem(); as p) { <span class="problem small" role="status">{{ p }}</span> }
  `,
})
export class JsonValue {
  readonly value = input<Json | undefined>();
  /** For a screen reader. */
  readonly label = input('');
  /** For a whole file: the editor may grow taller before it scrolls. */
  readonly tall = input(false, { transform: booleanAttribute });
  readonly changed = output<Json>();

  private readonly area = viewChild<ElementRef<HTMLTextAreaElement>>('area');
  /** Kept while typing so the caret stays where it is. Null shows the value's own text. */
  private readonly draft = signal<string | null>(null);
  protected readonly problem = signal<string | null>(null);
  protected readonly text = computed(() => this.draft() ?? (this.value() === undefined ? '' : JSON.stringify(this.value(), null, 2)));
  protected readonly tokens = computed(() => paintJson(this.text()));

  constructor() {
    // A value changed from outside (an undo, a field beside the editor) takes the place of what was typed.
    effect(() => {
      const value = JSON.stringify(this.value());
      untracked(() => {
        const draft = this.draft();
        if (draft === null) return;
        try {
          if (JSON.stringify(JSON.parse(draft)) !== value) this.forget();
        } catch {
          // Still being typed: what is typed stays.
        }
      });
    });
  }

  protected typed(text: string): void {
    this.draft.set(text);
    try {
      const value = JSON.parse(text) as Json;
      this.problem.set(null);
      this.changed.emit(value);
    } catch (e) {
      this.problem.set(`Not JSON yet: ${(e as Error).message}`);
    }
  }

  /** Tab indents by two spaces and Enter keeps the line's indent. */
  protected key(event: KeyboardEvent, area: HTMLTextAreaElement): void {
    if (event.ctrlKey || event.metaKey || event.altKey) return;
    const insert = event.key === 'Tab' && !event.shiftKey ? '  ' : event.key === 'Enter' ? newLineAt(area.value, area.selectionStart) : null;
    if (insert === null) return;
    event.preventDefault();
    // Typed through the browser, so its own undo still works.
    if (!document.execCommand('insertText', false, insert)) {
      area.setRangeText(insert, area.selectionStart, area.selectionEnd, 'end');
      this.typed(area.value);
    }
  }

  /** On blur, valid JSON is laid out again the way a file is written. */
  protected settle(): void {
    if (!this.problem()) this.forget();
  }

  private forget(): void {
    this.draft.set(null);
    this.problem.set(null);
    const area = this.area()?.nativeElement;
    if (area) area.value = this.text();
  }
}
