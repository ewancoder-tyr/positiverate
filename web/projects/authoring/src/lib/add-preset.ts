import { Component, computed, effect, inject, input, output, signal, untracked } from '@angular/core';
import { AuthoringApi } from './authoring-api';
import { FieldInfo, PresetInfo, PresetInput } from './contracts';
import { AppliedPreset, StepTask } from './preset-step';

export interface PresetStep {
  readonly taskId: string;
  readonly made: AppliedPreset;
}

/**
 * A preset is a sentence such as "hold a value" filled in with a reading, a value, and a time, which writes the step's target
 * and the check that grades it together. The constructor makes the step; the page puts it into the exercise.
 */
@Component({
  selector: 'app-add-preset',
  styleUrl: './add-preset.scss',
  template: `
    @if (!tasks().length) {
      <p class="muted small">This exercise has no task flown step by step to add a step to.</p>
    } @else if (presets().length) {
      <div class="presets">
        @for (g of groups(); track g.name) {
          <div class="group">
            <span class="eyebrow">{{ g.name }}</span>
            @for (p of g.presets; track p.id) {
              <button type="button" class="preset" [class.on]="p.id === preset()?.id" [attr.aria-pressed]="p.id === preset()?.id" (click)="choose(p.id)">{{ p.title }}</button>
            }
          </div>
        }
      </div>
      @if (tasks().length > 1) {
        <label>
          <span class="eyebrow">Task</span>
          <select (change)="taskId.set($any($event.target).value)">
            @for (t of tasks(); track t.id) { <option [value]="t.id" [selected]="t.id === task()">{{ t.title }}</option> }
          </select>
        </label>
      }
      @if (preset(); as p) {
        <p class="muted small">{{ p.summary }}</p>
        <div class="inputs">
          @for (i of asked(); track i.name) {
            <div class="input" [class.wide]="i.type === 'text'">
              <span class="eyebrow" [class.helped]="!!i.help" [attr.title]="i.help ?? null">{{ i.label }}</span>
              @switch (i.type) {
                @case ('field') {
                  <select class="mono" [attr.aria-label]="i.label" (change)="set(i, $any($event.target).value)">
                    @for (f of fields(); track f.name) { <option [value]="f.name" [selected]="f.name === values()[i.name]">{{ f.label }}@if (f.label !== f.name) { · {{ f.name }} }</option> }
                  </select>
                }
                @case ('category') {
                  <select [attr.aria-label]="i.label" (change)="set(i, $any($event.target).value)">
                    <option value="" [selected]="!values()[i.name]">None</option>
                    @for (c of categories(); track c) { <option [value]="c" [selected]="c === values()[i.name]">{{ c }}</option> }
                  </select>
                }
                @default {
                  @if (i.capture && fromSim()) {
                    <button type="button" class="capture small" [disabled]="busy()" (click)="capture(i)" title="Takes what the aircraft reads now for the reading chosen.">From the sim</button>
                  }
                  <input type="text" [attr.aria-label]="i.label" [class.mono]="i.type !== 'text'" spellcheck="false" [attr.list]="i.type === 'number' ? 'ref-variable' : null" [value]="values()[i.name] ?? ''" (input)="set(i, $any($event.target).value)" />
                }
              }
            </div>
          }
        </div>
        @if (needsStep()) { <p class="muted small">This one measures from the step before it, and the task has no step yet.</p> }
        <button type="button" class="ghost" [disabled]="busy() || needsStep()" (click)="make()">Add the step</button>
      }
      @if (problem(); as p) { <p class="problem" role="alert">{{ p }}</p> }
    }
  `,
})
export class AddPreset {
  readonly tasks = input.required<StepTask[]>();
  readonly fields = input.required<readonly FieldInfo[]>();
  readonly categories = input.required<readonly string[]>();
  /** The host has a sim to read a value from. */
  readonly fromSim = input(false);
  readonly add = output<PresetStep>();

  private readonly api = inject(AuthoringApi);
  protected readonly presets = signal<PresetInfo[]>([]);
  protected readonly preset = signal<PresetInfo | null>(null);
  protected readonly taskId = signal<string | null>(null);
  /** The first task while none is chosen, or while the one chosen is gone. */
  protected readonly task = computed(() => this.tasks().find((t) => t.id === this.taskId())?.id ?? this.tasks()[0]?.id ?? null);
  /** In the order the presets come. */
  protected readonly groups = computed(() => {
    const names = [...new Set(this.presets().map((p) => p.group))];
    return names.map((name) => ({ name, presets: this.presets().filter((p) => p.group === name) }));
  });
  /** Every input but the step before, which the task says. */
  protected readonly asked = computed(() => (this.preset()?.inputs ?? []).filter((i) => i.type !== 'previous'));
  /** The new step comes after it. */
  private readonly previous = computed(() => this.tasks().find((t) => t.id === this.task())?.last);
  /** The preset measures from the step before, and the task chosen has none. */
  protected readonly needsStep = computed(() => !!this.preset()?.inputs.some((i) => i.type === 'previous') && !this.previous());
  /** As text, by input name. */
  protected readonly values = signal<Record<string, string>>({});
  protected readonly busy = signal(false);
  protected readonly problem = signal<string | null>(null);

  constructor() {
    this.api.presets().then(
      (presets) => {
        this.presets.set(presets);
        this.choose(presets[0]?.id);
      },
      (e: Error) => this.problem.set(e.message),
    );
    // A unit follows the reading it belongs to. Until the fields are known it stays as the preset starts it.
    effect(() => {
      const fields = this.fields();
      untracked(() => this.followField(fields));
    });
  }

  protected choose(id: string | undefined): void {
    const preset = this.presets().find((p) => p.id === id) ?? null;
    this.preset.set(preset);
    this.values.set(Object.fromEntries((preset?.inputs ?? []).map((i) => [i.name, i.start])));
    this.problem.set(null);
  }

  protected set(input: PresetInput, value: string): void {
    this.values.update((values) => ({ ...values, [input.name]: value }));
    if (input.type === 'field') this.followField(this.fields());
  }

  /** Gives the unit input the unit of the reading chosen. */
  private followField(fields: readonly FieldInfo[]): void {
    const inputs = this.preset()?.inputs ?? [];
    const [field, unit] = [inputs.find((i) => i.type === 'field'), inputs.find((i) => i.type === 'unit')];
    const chosen = field && fields.find((f) => f.name === this.values()[field.name]);
    if (unit && chosen) this.values.update((values) => ({ ...values, [unit.name]: chosen.unit }));
  }

  /** Rounded to the digits the school shows that reading in. */
  protected async capture(input: PresetInput): Promise<void> {
    const field = this.fields().find((f) => f.name === this.values()[this.preset()?.inputs.find((i) => i.type === 'field')?.name ?? '']);
    this.busy.set(true);
    this.problem.set(null);
    try {
      const reading = field && (await this.api.readings()).values?.[field.name];
      if (reading === undefined || !field) this.problem.set(field ? 'No sim is connected, or the aircraft does not report this reading.' : 'Choose a reading first.');
      else this.set(input, String(Number(reading.toFixed(field.digits ?? 0))));
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }

  protected async make(): Promise<void> {
    const [preset, taskId] = [this.preset(), this.task()];
    if (!preset || !taskId) return;

    this.busy.set(true);
    this.problem.set(null);
    try {
      const previous = Object.fromEntries(preset.inputs.filter((i) => i.type === 'previous').map((i) => [i.name, this.previous() ?? '']));
      this.add.emit({ taskId, made: await this.api.applyPreset(preset.id, { ...this.values(), ...previous }) });
    } catch (e) {
      this.problem.set((e as Error).message);
    } finally {
      this.busy.set(false);
    }
  }
}
