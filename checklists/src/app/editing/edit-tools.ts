import { NgComponentOutlet } from '@angular/common';
import { Component, Type, computed, input, linkedSignal, output, signal } from '@angular/core';
import { Checklist, Variant } from '../../checklist';
import { problems } from './problems';
import { read, tidy } from './tidy';

/** Set by the build: true only in the one `npm run author` makes. */
declare const AUTHORING: boolean;

const CONFIRM_MS = 3000;

/** What is done with an edited checklist as a whole: back to the original, out to a file, in from one. */
@Component({
  selector: 'app-edit-tools',
  imports: [NgComponentOutlet],
  styleUrl: './edit-tools.scss',
  template: `
    <p class="state">
      @if (!edited()) {
        Changes are saved on this device as you make them.
      } @else if (outdated()) {
        Your copy, saved on this device. The original has changed since you began it.
      } @else {
        Your copy, saved on this device.
      }
    </p>
    <div class="tools">
      <button type="button" (click)="export()">Export</button>
      <button type="button" (click)="file.click()">Import</button>
      <input #file type="file" accept=".json,application/json" hidden (change)="import(file)" />
      @if (edited()) {
        <button type="button" [class.armed]="armed()" (click)="resetAll()">
          {{ armed() ? 'Tap again to reset' : 'Reset to original' }}
        </button>
      }
      @if (saveAsDefault(); as button) {
        <ng-container
          *ngComponentOutlet="
            button;
            inputs: { aircraft: aircraft(), checklist: checklist(), ready: edited() && !faults().length }
          "
        />
      }
    </div>
    @if (said()) {
      <p class="said" role="status">{{ said() }}</p>
    }
    @if (faults().length) {
      <ul class="faults">
        @for (fault of faults(); track fault) {
          <li>{{ fault }}</li>
        }
      </ul>
    }
  `,
})
export class EditTools {
  readonly aircraft = input.required<string>();
  readonly checklist = input.required<Checklist>();
  readonly variants = input<readonly Variant[]>([]);
  /** Whether the checklist differs from the one the app came with, and whether that one changed meanwhile. */
  readonly edited = input(false);
  readonly outdated = input(false);
  readonly imported = output<Checklist>();
  readonly restored = output<void>();

  /**
   * The button that writes the library, where the build has it. It is loaded apart, behind a constant the
   * build knows, so no other build carries a line of it.
   */
  protected readonly saveAsDefault = signal<Type<unknown> | null>(null);
  protected readonly faults = computed(() => problems(this.checklist(), this.variants()));
  /** The answer to the last thing asked for. It is about one wording, and goes with the next change. */
  protected readonly said = linkedSignal<Checklist, string>({ source: this.checklist, computation: () => '' });
  /** Reset to original drops every edit of the checklist, so it takes a second tap. */
  protected readonly armed = signal(false);
  private disarm?: ReturnType<typeof setTimeout>;

  constructor() {
    if (AUTHORING) void import('./save-as-default').then((file) => this.saveAsDefault.set(file.SaveAsDefault));
  }

  protected export(): void {
    const link = document.createElement('a');
    link.href = URL.createObjectURL(
      new Blob([JSON.stringify(tidy(this.checklist()), null, 2) + '\n'], { type: 'application/json' }),
    );
    link.download = `${this.aircraft()}-${this.checklist().id}.json`;
    link.click();
    URL.revokeObjectURL(link.href);
  }

  protected async import(file: HTMLInputElement): Promise<void> {
    const chosen = file.files?.[0];
    // The same file can be chosen again.
    file.value = '';
    if (!chosen) return;
    let checklist: Checklist | null = null;
    try {
      checklist = read(JSON.parse(await chosen.text()));
    } catch {
      // Not JSON: said below.
    }
    if (!checklist) {
      this.said.set('Unable: that file is not a checklist.');
      return;
    }
    // It replaces this checklist, whichever one it was exported from.
    this.imported.emit({ ...checklist, id: this.checklist().id });
  }

  protected resetAll(): void {
    clearTimeout(this.disarm);
    if (!this.armed()) {
      this.armed.set(true);
      this.disarm = setTimeout(() => this.armed.set(false), CONFIRM_MS);
      return;
    }
    this.armed.set(false);
    this.restored.emit();
  }
}
