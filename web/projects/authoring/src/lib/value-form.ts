import { Component, computed, input, output } from '@angular/core';
import { labelFor } from './editor-layout';
import { JsonValue } from './json-value';
import { FormContext, Json, JsonObject, NAMED_BY, ValueKind, asKind, inside, isFamily, isObject, numberOf, parametersOf, startOf, summaryOf } from './shape-values';

/**
 * One value of a course's file as a form made from the engine's description. It draws itself for what is inside.
 * A type it doesn't know and a property the description doesn't name are edited as JSON, so nothing in a file is lost or hidden.
 * Where a text names something else of the course, or a number may be a variable, the field offers the ones there are,
 * from the lists its page puts in the document (`reference-lists`).
 * It keeps nothing: the value comes in, and every change goes out whole.
 */
@Component({
  selector: 'app-value-form',
  styleUrl: './value-form.scss',
  imports: [JsonValue],
  template: `
    @switch (mode()) {
      @case ('text') {
        @if (kind().choices; as choices) {
          <select (change)="changed.emit($any($event.target).value)">
            @if (!choices.includes(text())) { <option [value]="text()" selected>{{ text() }}</option> }
            @for (c of choices; track c) { <option [value]="c" [selected]="c === text()">{{ c }}</option> }
          </select>
        } @else if (kind().refers; as refers) {
          <input type="text" class="mono" spellcheck="false" [attr.list]="'ref-' + refers" [value]="text()" (input)="changed.emit($any($event.target).value)" />
        } @else {
          <textarea [rows]="rows()" [value]="text()" (input)="changed.emit($any($event.target).value)"></textarea>
        }
      }
      @case ('field') {
        <select class="mono" (change)="changed.emit($any($event.target).value)">
          @if (!known()) { <option [value]="text()" selected>{{ text() }}</option> }
          @for (f of context().fields; track f.name) { <option [value]="f.name" [selected]="f.name === text()">{{ f.label }}@if (f.label !== f.name) { · {{ f.name }} }</option> }
        </select>
      }
      @case ('number') {
        <input type="text" class="mono number" inputmode="decimal" spellcheck="false" list="ref-variable" [value]="text()" (change)="changed.emit(number($any($event.target).value))" title="A number, or a variable of the course by its name: $vy" />
      }
      @case ('flag') {
        <input type="checkbox" [checked]="value() === true" (change)="changed.emit($any($event.target).checked)" />
      }
      @case ('condition') {
        <div class="condition">
          @if (fieldParameter(); as p) { <app-value-form class="reading" [kind]="p" [value]="object()[p.name]" [context]="context()" (changed)="set(p.name, $event)" /> }
          <select class="mono op" aria-label="How it is compared" [attr.title]="kindNow()?.summary ?? null" (change)="become($any($event.target).value)">
            @if (!kindNow()) { <option [value]="named()" selected>{{ named() }}</option> }
            @for (k of context().kinds.condition; track k.name) { <option [value]="k.name" [selected]="k.name === named()" [attr.title]="k.summary">{{ k.name }}</option> }
          </select>
          @for (p of inline(); track p.name) {
            <span class="with">
              @if (p.name !== 'value') { <span class="eyebrow">{{ label(p.name) }}@if (!p.required) { <button type="button" class="less" (click)="remove(p.name)" [attr.aria-label]="'Remove ' + label(p.name)">×</button> }</span> }
              <app-value-form [kind]="p" [value]="object()[p.name]" [context]="context()" (changed)="set(p.name, $event)" />
            </span>
          }
          @if (absent().length) {
            <select class="more" aria-label="Add a property" (change)="add($any($event.target))">
              <option value="">…</option>
              @for (p of absent(); track p.name) { <option [value]="p.name">{{ label(p.name) }}</option> }
            </select>
          }
          @if (kindNow(); as k) { <span class="muted small says">{{ k.summary }}</span> }
        </div>
      }
      @case ('object') {
        <div class="object">
          @if (chooser(); as f) {
            <div class="property">
              <span class="eyebrow name">Kind</span>
              <span class="kind">
                <select class="mono" (change)="become($any($event.target).value)">
                  @if (!kindNow()) { <option [value]="named()" selected>{{ named() }}</option> }
                  @for (k of context().kinds[f]; track k.name) { <option [value]="k.name" [selected]="k.name === named()">{{ k.name }}</option> }
                </select>
                @if (kindNow(); as k) { <span class="muted small">{{ k.summary }}</span> }
              </span>
            </div>
          }
          @for (p of shown(); track p.name) {
            <div class="property" [class.wide]="p.type === 'object' || p.type === 'list' || p.type === 'map'">
              <span class="eyebrow name" [class.helped]="!!p.help" [attr.title]="p.help ?? null">
                {{ label(p.name) }}
                @if (!p.required) { <button type="button" class="less" (click)="remove(p.name)" [attr.aria-label]="'Remove ' + label(p.name)">×</button> }
              </span>
              <app-value-form [kind]="p" [value]="object()[p.name]" [context]="context()" (changed)="set(p.name, $event)" />
            </div>
          }
          @for (name of unknown(); track name) {
            <div class="property wide">
              <span class="eyebrow name">{{ name }} <button type="button" class="less" (click)="remove(name)" [attr.aria-label]="'Remove ' + name">×</button></span>
              <app-json-value [value]="object()[name]" (changed)="set(name, $event)" />
            </div>
          }
          @if (absent().length) {
            <select class="more" aria-label="Add a property" (change)="add($any($event.target))">
              <option value="">Add…</option>
              @for (p of absent(); track p.name) { <option [value]="p.name">{{ label(p.name) }}</option> }
            </select>
          }
        </div>
      }
      @case ('list') {
        <div class="list">
          @for (item of list(); track $index) {
            <div class="item">
              @if (folded()) {
                <details>
                  <summary><span class="at">{{ $index + 1 }}</span> {{ summary(item, $index) }}</summary>
                  <app-value-form [kind]="inner()" [value]="item" [context]="context()" (changed)="setAt($index, $event)" />
                </details>
              } @else {
                <app-value-form [kind]="inner()" [value]="item" [context]="context()" (changed)="setAt($index, $event)" />
              }
              <span class="order">
                <button type="button" class="less" [disabled]="$first" (click)="move($index, -1)" aria-label="Move up">↑</button>
                <button type="button" class="less" [disabled]="$last" (click)="move($index, 1)" aria-label="Move down">↓</button>
                <button type="button" class="less" (click)="removeAt($index)" aria-label="Remove">×</button>
              </span>
            </div>
          }
          <button type="button" class="more" (click)="append()">+ Add</button>
        </div>
      }
      @case ('map') {
        <div class="list">
          @for (name of names(); track name) {
            <div class="item entry">
              <span class="mono small key">{{ name }}</span>
              <app-value-form [kind]="inner()" [value]="object()[name]" [context]="context()" (changed)="set(name, $event)" />
              <span class="order"><button type="button" class="less" (click)="remove(name)" aria-label="Remove">×</button></span>
            </div>
          }
          <span class="new-key">
            <input type="text" class="mono" spellcheck="false" placeholder="Name" #key (keydown.enter)="addKey(key)" />
            <button type="button" class="more" (click)="addKey(key)">Add</button>
          </span>
        </div>
      }
      @default {
        <app-json-value [value]="value()" (changed)="changed.emit($event)" />
      }
    }
  `,
})
export class ValueForm {
  readonly kind = input.required<ValueKind>();
  readonly value = input<Json | undefined>();
  readonly context = input.required<FormContext>();
  /** Not drawn here: something else on the page edits them. */
  readonly omit = input<readonly string[]>([]);
  /** Null where a number was emptied. */
  readonly changed = output<Json>();

  protected readonly label = (name: string) => labelFor(this.family() ?? this.kind().of, name);
  protected readonly number = numberOf;
  protected readonly summary = summaryOf;
  protected readonly text = computed(() => (this.value() === undefined || this.value() === null ? '' : String(this.value())));
  protected readonly rows = computed(() => Math.min(10, this.text().split('\n').reduce((rows, line) => rows + Math.max(1, Math.ceil(line.length / 90)), 0)));
  protected readonly object = computed<JsonObject>(() => { const value = this.value(); return isObject(value) ? value : {}; });
  protected readonly list = computed<Json[]>(() => { const value = this.value(); return Array.isArray(value) ? value : []; });
  protected readonly names = computed(() => Object.keys(this.object()));
  protected readonly inner = computed(() => inside(this.kind()));

  /** A check and a pattern are drawn as objects, a condition as one row, and an unknown type as JSON. */
  protected readonly mode = computed(() => {
    const type = this.kind().type;
    return type === 'condition' ? 'condition' : isFamily(type) ? 'object' : ['text', 'number', 'flag', 'field', 'object', 'list', 'map'].includes(type) ? type : 'json';
  });
  protected readonly family = computed(() => { const type = this.kind().type; return isFamily(type) ? type : null; });
  protected readonly named = computed(() => { const family = this.family(); return family ? String(this.object()[NAMED_BY[family]] ?? '') : ''; });
  protected readonly kindNow = computed(() => { const family = this.family(); return family ? this.context().kinds[family].find((k) => k.name === this.named()) : undefined; });
  /** Lists of objects are folded, each under a few words that tell it from the next. */
  protected readonly folded = computed(() => this.inner().type === 'object' || (isFamily(this.inner().type) && this.inner().type !== 'condition'));
  /** Null when something else on the page chooses the kind. */
  protected readonly chooser = computed(() => { const family = this.family(); return family && !this.omit().includes(NAMED_BY[family]) ? family : null; });
  /** A condition's reading comes first in its row, the rest after how it is compared. */
  protected readonly fieldParameter = computed(() => this.parameters().find((p) => p.name === 'field'));
  protected readonly inline = computed(() => this.shown().filter((p) => p.name !== 'field').sort((a, b) => Number(b.name === 'value') - Number(a.name === 'value')));
  protected readonly known = computed(() => this.context().fields.some((f) => f.name === this.text()));

  private readonly parameters = computed(() => parametersOf(this.kind(), this.value(), this.context()).filter((p) => !this.omit().includes(p.name)));
  private readonly namedBy = computed(() => { const family = this.family(); return family ? NAMED_BY[family] : null; });
  protected readonly shown = computed(() => this.parameters().filter((p) => p.required || p.name in this.object()));
  protected readonly absent = computed(() => this.parameters().filter((p) => !p.required && !(p.name in this.object())));
  /** Written, but not named by the engine's description. */
  protected readonly unknown = computed(() => this.names().filter((name) => name !== this.namedBy() && !this.omit().includes(name) && !this.parameters().some((p) => p.name === name)));

  protected become(name: string): void {
    const family = this.family();
    if (family) this.changed.emit(asKind(family, name, this.object(), this.context()));
  }

  protected set(name: string, value: Json): void {
    this.changed.emit({ ...this.object(), [name]: value });
  }

  protected remove(name: string): void {
    this.changed.emit(Object.fromEntries(Object.entries(this.object()).filter(([key]) => key !== name)));
  }

  protected add(select: HTMLSelectElement): void {
    const parameter = this.parameters().find((p) => p.name === select.value);
    select.value = '';
    if (parameter) this.set(parameter.name, startOf(parameter, this.context()));
  }

  protected addKey(input: HTMLInputElement): void {
    const name = input.value.trim();
    if (!name || name in this.object()) return;
    input.value = '';
    this.set(name, startOf(this.inner(), this.context()));
  }

  protected setAt(index: number, value: Json): void {
    this.changed.emit(this.list().map((item, at) => (at === index ? value : item)));
  }

  protected removeAt(index: number): void {
    this.changed.emit(this.list().filter((_, at) => at !== index));
  }

  protected move(index: number, by: number): void {
    const list = [...this.list()];
    [list[index], list[index + by]] = [list[index + by], list[index]];
    this.changed.emit(list);
  }

  protected append(): void {
    this.changed.emit([...this.list(), startOf(this.inner(), this.context())]);
  }
}
