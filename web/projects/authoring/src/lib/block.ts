import { NgTemplateOutlet } from '@angular/common';
import { Component, TemplateRef, booleanAttribute, contentChild, input, output, signal } from '@angular/core';
import { JsonValue } from './json-value';
import { Json } from './shape-values';

/**
 * One block of a course: a stage, a task, a step, a check. Its head folds it, edits it as JSON, moves it, deletes it.
 * The content template is rendered only while the block is open.
 */
@Component({
  selector: 'app-block',
  styleUrl: './block.scss',
  imports: [NgTemplateOutlet, JsonValue],
  template: `
    <section class="block" [class]="'tone-' + tone()" [class.open]="open()">
      <header>
        <button type="button" class="head" [attr.aria-expanded]="open()" (click)="open.set(!open())">
          <span class="fold" aria-hidden="true">{{ open() ? '▾' : '▸' }}</span>
          <span class="what">{{ label() }}</span>
          <span class="title">{{ title() }}</span>
          @if (note()) { <span class="note mono">{{ note() }}</span> }
        </button>
        <span class="acts">
          @if (value() !== undefined) { <button type="button" class="act mono" [class.on]="asJson()" [attr.aria-pressed]="asJson()" title="Edit this block as JSON" (click)="json()">{{ '{ }' }}</button> }
          @if (ordered()) {
            <button type="button" class="act" [disabled]="first()" title="Move up" aria-label="Move up" (click)="move.emit(-1)">↑</button>
            <button type="button" class="act" [disabled]="last()" title="Move down" aria-label="Move down" (click)="move.emit(1)">↓</button>
          }
          @if (removable()) { <button type="button" class="act remove" title="Delete" [attr.aria-label]="'Delete ' + label()" (click)="remove.emit()">Delete</button> }
        </span>
      </header>
      @if (open()) {
        <div class="body">
          @if (asJson()) {
            <app-json-value [value]="value()" [label]="label() + ' as JSON'" (changed)="changed.emit($event)" />
          } @else if (content(); as c) {
            <ng-container [ngTemplateOutlet]="c" />
          }
        </div>
      }
    </section>
  `,
})
export class Block {
  /** What the block is: "Step 2", "Check". */
  readonly label = input.required<string>();
  readonly title = input('');
  /** A short technical note beside the title: an id, a kind. */
  readonly note = input('');
  /** Sets its color: stage, lesson, task, step, check. */
  readonly tone = input('plain');
  /** For editing it as JSON. */
  readonly value = input<Json | undefined>();
  /** It stands in a list it can be moved in. */
  readonly ordered = input(false, { transform: booleanAttribute });
  readonly first = input(false, { transform: booleanAttribute });
  readonly last = input(false, { transform: booleanAttribute });
  readonly removable = input(false, { transform: booleanAttribute });
  readonly startOpen = input(false, { transform: booleanAttribute });

  /** The whole value, edited as JSON. */
  readonly changed = output<Json>();
  readonly move = output<-1 | 1>();
  readonly remove = output<void>();

  protected readonly content = contentChild(TemplateRef);
  protected readonly open = signal(false);
  protected readonly asJson = signal(false);

  constructor() {
    // Read once: after that the fold is the author's.
    queueMicrotask(() => this.startOpen() && this.open.set(true));
  }

  protected json(): void {
    this.asJson.set(!this.asJson());
    if (this.asJson()) this.open.set(true);
  }
}
