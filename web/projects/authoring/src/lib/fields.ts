import { Component, computed, input, output } from '@angular/core';
import { labelFor } from './editor-layout';
import { FormContext, Json, JsonObject, NAMED_BY, ValueKind, asKind, isFamily, isObject, parametersOf, startOf } from './shape-values';
import { ValueForm } from './value-form';
import { KindParameter } from './contracts';

/** Texts that are a word or two. */
const SHORT = ['id', 'unit', 'author', 'aircraft', 'aircraftName', 'licence', 'source', 'relativeTo', 'exerciseId', 'movedLabel'];

/**
 * The fields an author meets first, with everything else folded under Advanced.
 * Which come first is the `main` list; what each field is comes from the engine's description, and each is drawn by the generic form.
 */
@Component({
  selector: 'app-fields',
  styleUrl: './fields.scss',
  imports: [ValueForm],
  template: `
    @if (part() !== 'advanced') {
      <div class="grid">
        @if (family(); as f) {
          <div class="field">
            <span class="eyebrow">How it is graded</span>
            <select class="mono" (change)="become($any($event.target).value)">
              @if (!kindNow()) { <option [value]="named()" selected>{{ named() }}</option> }
              @for (k of context().kinds[f]; track k.name) { <option [value]="k.name" [selected]="k.name === named()">{{ k.name }}</option> }
            </select>
          </div>
          @if (kindNow(); as k) { <p class="muted small says">{{ k.summary }}</p> }
        }
        @for (p of first(); track p.name) {
          <div class="field" [class.wide]="wide(p)">
            <span class="eyebrow" [class.helped]="!!p.help" [attr.title]="p.help ?? null">
              {{ label(p.name) }}
              @if (boxed(p) && has(p)) { <button type="button" class="less" (click)="remove(p.name)">Remove</button> }
            </span>
            @if (boxed(p) && !has(p)) {
              <button type="button" class="more" (click)="set(p, start(p))">+ Add</button>
            } @else {
              <app-value-form [kind]="p" [value]="object()[p.name]" [context]="context()" (changed)="set(p, $event)" />
            }
          </div>
        }
      </div>
    }
    @if (part() !== 'main' && hasRest()) {
      <details class="advanced">
        <summary>Advanced @if (restSet(); as n) { <span class="muted small">{{ n }} set</span> }</summary>
        <app-value-form [kind]="kind()" [value]="value()" [omit]="drawnElsewhere()" [context]="context()" (changed)="changed.emit($event)" />
      </details>
    }
  `,
})
export class Fields {
  readonly kind = input.required<ValueKind>();
  readonly value = input<Json | undefined>();
  readonly context = input.required<FormContext>();
  /** Drawn first, in this order. A name that begins with "?" is drawn first only when the thing has it. */
  readonly main = input<readonly string[]>([]);
  /** Never drawn here: the page edits them its own way. */
  readonly hide = input<readonly string[]>([]);
  readonly part = input<'main' | 'advanced' | 'both'>('both');
  readonly changed = output<Json>();

  protected readonly object = computed<JsonObject>(() => { const value = this.value(); return isObject(value) ? value : {}; });
  protected readonly family = computed(() => { const type = this.kind().type; return isFamily(type) ? type : null; });
  protected readonly named = computed(() => { const family = this.family(); return family ? String(this.object()[NAMED_BY[family]] ?? '') : ''; });
  protected readonly kindNow = computed(() => { const family = this.family(); return family ? this.context().kinds[family].find((k) => k.name === this.named()) : undefined; });
  private readonly parameters = computed(() => parametersOf(this.kind(), this.value(), this.context()));

  private readonly firstNames = computed(() =>
    this.main()
      .filter((name) => !name.startsWith('?') || name.slice(1) in this.object())
      .map((name) => name.replace(/^\?/, ''))
      .filter((name) => !this.hide().includes(name)),
  );
  protected readonly first = computed(() => this.firstNames().map((name) => this.parameters().find((p) => p.name === name)).filter((p): p is KindParameter => !!p));
  /** Left out of the Advanced form: what is drawn first, what the page draws, and the kind chosen above. */
  protected readonly drawnElsewhere = computed(() => { const family = this.family(); return [...this.first().map((p) => p.name), ...this.hide(), ...(family ? [NAMED_BY[family]] : [])]; });
  private readonly rest = computed(() => this.parameters().filter((p) => !this.drawnElsewhere().includes(p.name)));
  private readonly unknown = computed(() => Object.keys(this.object()).filter((name) => !this.drawnElsewhere().includes(name) && !this.parameters().some((p) => p.name === name)));
  protected readonly hasRest = computed(() => this.rest().length + this.unknown().length > 0);
  /** How many properties under Advanced are set. */
  protected readonly restSet = computed(() => this.rest().filter((p) => p.name in this.object()).length + this.unknown().length);

  protected label(name: string): string {
    return labelFor(this.family() ?? this.kind().of, name);
  }

  protected has(p: KindParameter): boolean {
    return p.name in this.object();
  }

  /** An object that need not be there is added and removed whole, never half filled in. */
  protected boxed(p: KindParameter): boolean {
    return p.type === 'object' && !p.required;
  }

  /** A list, an object, or a sentence takes a whole row. A word or two (an id, a unit) stands beside others. */
  protected wide(p: KindParameter): boolean {
    return ['object', 'list', 'map'].includes(p.type) || (p.type === 'text' && !p.choices && !p.refers && !SHORT.includes(p.name));
  }

  protected start(p: KindParameter): Json {
    return startOf(p, this.context());
  }

  /** An optional property that was emptied is removed. */
  protected set(p: KindParameter, value: Json): void {
    const empty = value === '' || value === null || (Array.isArray(value) && !value.length);
    if (empty && !p.required) this.remove(p.name);
    else this.changed.emit({ ...this.object(), [p.name]: value });
  }

  protected remove(name: string): void {
    this.changed.emit(Object.fromEntries(Object.entries(this.object()).filter(([key]) => key !== name)));
  }

  protected become(name: string): void {
    const family = this.family();
    if (family) this.changed.emit(asKind(family, name, this.object(), this.context()));
  }
}
