import { Component, ElementRef, Injector, afterNextRender, inject, input, output, signal } from '@angular/core';
import { Checklist, Group, Item, ItemVariant, List, Variant } from '../../checklist';
import {
  freshId,
  inserted,
  listMoved,
  moved,
  slug,
  withGroup,
  withItem,
  withList,
  withVariant,
  without,
} from './changes';

/**
 * One checklist laid open for writing, in the shape it is run in: groups of lists of lines. Every change gives
 * the whole new checklist to its host, which keeps it; nothing is held here but what is unfolded.
 */
@Component({
  selector: 'app-checklist-editor',
  styleUrl: './checklist-editor.scss',
  template: `
    @let all = checklist();
    <section class="sheet">
      <label>Title <input [value]="all.title" (change)="set({ title: text($event) })" /></label>
      <label>Summary <input [value]="all.summary" (change)="set({ summary: text($event) })" /></label>
      <label>
        Rules, one per line
        <textarea [value]="all.rules?.join('\\n') ?? ''" (change)="setRules(text($event))"></textarea>
      </label>
      <label>Source <textarea [value]="all.source ?? ''" (change)="set({ source: text($event) })"></textarea></label>
    </section>

    @for (group of all.groups; track $index; let g = $index) {
      <section class="group">
        <div class="head">
          <input
            class="group-title"
            aria-label="Group title"
            placeholder="Group title"
            [value]="group.title"
            (change)="retitleGroup(g, text($event))"
          />
          <button type="button" aria-label="Move group up" [disabled]="g === 0" (click)="moveGroup(g, -1)">↑</button>
          <button
            type="button"
            aria-label="Move group down"
            [disabled]="g === all.groups.length - 1"
            (click)="moveGroup(g, 1)"
          >
            ↓
          </button>
          <button type="button" class="danger" aria-label="Delete group" (click)="removeGroup(g)">✕</button>
        </div>

        @for (list of group.lists; track $index; let l = $index) {
          @let open = openList() === g + '/' + l;
          <article class="list" [class.open]="open">
            <div class="head">
              <button type="button" class="name" [attr.aria-expanded]="open" (click)="unfold(g, l)">
                <span>{{ list.title || 'New list' }}</span>
                <span class="count">{{ list.items.length }}</span>
              </button>
              <button type="button" aria-label="Move list up" (click)="moveList(g, l, -1)">↑</button>
              <button type="button" aria-label="Move list down" (click)="moveList(g, l, 1)">↓</button>
            </div>
            @if (open) {
              <div class="sheet">
                <label>Title <input [value]="list.title" (change)="retitleList(g, l, text($event))" /></label>
                <label>
                  When
                  <textarea
                    rows="1"
                    placeholder="The condition for running it, if any"
                    [value]="list.when ?? ''"
                    (change)="setList(g, l, { when: line($event) })"
                  ></textarea>
                </label>
                <label>
                  Why
                  <textarea [value]="list.why ?? ''" (change)="setList(g, l, { why: text($event) })"></textarea>
                </label>
              </div>
              <ul class="lines">
                @for (row of list.items; track $index; let i = $index) {
                  @let told = openLine() === i;
                  <li>
                    <textarea
                      class="item"
                      rows="1"
                      aria-label="Item"
                      placeholder="Item"
                      [value]="row.item"
                      (change)="setItem(g, l, i, { item: line($event) })"
                    ></textarea>
                    <textarea
                      class="action"
                      rows="1"
                      aria-label="Action"
                      placeholder="ACTION"
                      [value]="row.action"
                      (change)="setItem(g, l, i, { action: line($event) })"
                    ></textarea>
                    <button
                      type="button"
                      class="more"
                      aria-label="More about this line"
                      [attr.aria-expanded]="told"
                      (click)="openLine.set(told ? null : i)"
                    >
                      ⋯
                    </button>
                    @if (told) {
                      <div class="about">
                        <label>
                          Detail
                          <textarea
                            placeholder="How or why"
                            [value]="row.detail ?? ''"
                            (change)="setItem(g, l, i, { detail: text($event) })"
                          ></textarea>
                        </label>
                        <label>
                          Note
                          <textarea
                            placeholder="A difference from the POH or another source"
                            [value]="row.note ?? ''"
                            (change)="setItem(g, l, i, { note: text($event) })"
                          ></textarea>
                        </label>
                        @for (variant of variants(); track variant.id) {
                          @let own = row.variants?.[variant.id];
                          <fieldset>
                            <legend>{{ variant.label }}</legend>
                            <label class="tick">
                              <input
                                type="checkbox"
                                [checked]="own !== null"
                                (change)="setVariant(g, l, i, variant.id, own === null ? undefined : null)"
                              />
                              Has this line
                            </label>
                            @if (own !== null) {
                              <textarea
                                class="item"
                                rows="1"
                                [attr.aria-label]="'Item on ' + variant.label"
                                [placeholder]="row.item"
                                [value]="own?.item ?? ''"
                                (change)="setVariant(g, l, i, variant.id, { item: line($event), action: own?.action })"
                              ></textarea>
                              <textarea
                                class="action"
                                rows="1"
                                [attr.aria-label]="'Action on ' + variant.label"
                                [placeholder]="row.action"
                                [value]="own?.action ?? ''"
                                (change)="setVariant(g, l, i, variant.id, { item: own?.item, action: line($event) })"
                              ></textarea>
                            }
                          </fieldset>
                        }
                        <div class="actions">
                          <button type="button" [disabled]="i === 0" (click)="moveItem(g, l, i, -1)">↑ Up</button>
                          <button type="button" [disabled]="i === list.items.length - 1" (click)="moveItem(g, l, i, 1)">
                            ↓ Down
                          </button>
                          <button type="button" (click)="addItem(g, l, i + 1)">Add below</button>
                          <button type="button" class="danger" (click)="removeItem(g, l, i)">Delete</button>
                        </div>
                      </div>
                    }
                  </li>
                }
              </ul>
              <div class="actions">
                <button type="button" class="danger" (click)="removeList(g, l)">Delete list</button>
                <button type="button" (click)="addItem(g, l, list.items.length)">Add line</button>
              </div>
            }
          </article>
        }
        <button type="button" class="add" (click)="addList(g)">Add list</button>
      </section>
    }
    <button type="button" class="add" (click)="addGroup()">Add group</button>
  `,
})
export class ChecklistEditor {
  readonly checklist = input.required<Checklist>();
  /**
   * The checklist as the app came with it. An id found there is part of addresses other sites link to and is
   * kept when its title changes; a group or list made here is named after its title until it gets there.
   */
  readonly original = input.required<Checklist>();
  readonly variants = input<readonly Variant[]>([]);
  readonly changed = output<Checklist>();

  /** The list laid open, as `group/list` by place: an id can change while its title is written. */
  protected readonly openList = signal<string | null>(null);
  /** The line of that list whose detail, note, and variants are shown. */
  protected readonly openLine = signal<number | null>(null);

  private readonly host: ElementRef<HTMLElement> = inject(ElementRef);
  private readonly injector = inject(Injector);

  protected text(event: Event): string {
    return (event.target as HTMLInputElement | HTMLTextAreaElement).value;
  }

  /** A text that is one line wherever it is shown. */
  protected line(event: Event): string {
    return this.text(event).replace(/\s+/g, ' ');
  }

  protected set(patch: Partial<Checklist>): void {
    this.changed.emit({ ...this.checklist(), ...patch });
  }

  protected setRules(text: string): void {
    this.set({ rules: text.split('\n').filter((rule) => rule.trim()) });
  }

  protected unfold(g: number, l: number): void {
    const place = `${g}/${l}`;
    this.openList.set(this.openList() === place ? null : place);
    this.openLine.set(null);
  }

  protected retitleGroup(g: number, title: string): void {
    const groups = this.checklist().groups;
    const made = !this.original().groups.some((group) => group.id === groups[g]!.id);
    const id = made ? freshId(slug(title) || 'group', without(groups, g).map(idOf)) : groups[g]!.id;
    this.changed.emit(withGroup(this.checklist(), g, (group) => ({ ...group, id, title })));
  }

  protected moveGroup(g: number, by: number): void {
    this.fold();
    this.set({ groups: moved(this.checklist().groups, g, g + by) });
  }

  protected removeGroup(g: number): void {
    this.fold();
    this.set({ groups: without(this.checklist().groups, g) });
  }

  protected addGroup(): void {
    const groups = this.checklist().groups;
    this.set({ groups: [...groups, { id: freshId('group', groups.map(idOf)), title: '', lists: [] }] });
    this.focus('.group:last-of-type .group-title');
  }

  protected retitleList(g: number, l: number, title: string): void {
    const id = this.checklist().groups[g]!.lists[l]!.id;
    const made = !this.lists(this.original()).some((list) => list.id === id);
    const others = this.lists(this.checklist())
      .map(idOf)
      .filter((other) => other !== id);
    this.setList(g, l, { title, id: made ? freshId(slug(title) || 'list', others) : id });
  }

  protected setList(g: number, l: number, patch: Partial<List>): void {
    this.changed.emit(withList(this.checklist(), g, l, (list) => ({ ...list, ...patch })));
  }

  protected moveList(g: number, l: number, by: -1 | 1): void {
    const next = listMoved(this.checklist(), g, l, by);
    if (!next) return;
    if (this.openList() === `${g}/${l}`) this.openList.set(`${next.g}/${next.l}`);
    else this.fold();
    this.changed.emit(next.checklist);
  }

  protected removeList(g: number, l: number): void {
    this.fold();
    this.changed.emit(withGroup(this.checklist(), g, (group) => ({ ...group, lists: without(group.lists, l) })));
  }

  protected addList(g: number): void {
    const list: List = { id: freshId('list', this.lists(this.checklist()).map(idOf)), title: '', items: [] };
    const at = this.checklist().groups[g]!.lists.length;
    this.changed.emit(withGroup(this.checklist(), g, (group) => ({ ...group, lists: [...group.lists, list] })));
    this.openList.set(`${g}/${at}`);
    this.openLine.set(null);
    this.focus('.list.open .sheet input');
  }

  protected setItem(g: number, l: number, i: number, patch: Partial<Item>): void {
    this.changed.emit(withItem(this.checklist(), g, l, i, (item) => ({ ...item, ...patch })));
  }

  protected setVariant(g: number, l: number, i: number, variant: string, own: ItemVariant | null | undefined): void {
    this.changed.emit(withItem(this.checklist(), g, l, i, (item) => withVariant(item, variant, own)));
  }

  protected moveItem(g: number, l: number, i: number, by: number): void {
    this.openLine.set(i + by);
    this.setList(g, l, { items: moved(this.checklist().groups[g]!.lists[l]!.items, i, i + by) });
  }

  protected removeItem(g: number, l: number, i: number): void {
    this.openLine.set(null);
    this.setList(g, l, { items: without(this.checklist().groups[g]!.lists[l]!.items, i) });
  }

  protected addItem(g: number, l: number, at: number): void {
    this.openLine.set(null);
    this.setList(g, l, { items: inserted(this.checklist().groups[g]!.lists[l]!.items, at, { item: '', action: '' }) });
    this.focus(`.list.open .lines > li:nth-child(${at + 1}) .item`);
  }

  private lists(checklist: Checklist): List[] {
    return checklist.groups.flatMap((group) => group.lists);
  }

  private fold(): void {
    this.openList.set(null);
    this.openLine.set(null);
  }

  /** What was just added is what is written next. */
  private focus(selector: string): void {
    afterNextRender(() => this.host.nativeElement.querySelector<HTMLElement>(selector)?.focus(), {
      injector: this.injector,
    });
  }
}

const idOf = (one: Group | List): string => one.id;
