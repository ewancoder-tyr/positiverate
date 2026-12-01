import { Checklist, Group, Item, ItemVariant, List } from '../../checklist';

/** What can stand in an address: lower-case letters, digits, single hyphens. */
export const ID = /^[a-z0-9]+(-[a-z0-9]+)*$/;

export function moved<T>(all: readonly T[], from: number, to: number): T[] {
  const next = [...all];
  if (to < 0 || to >= all.length) return next;
  next.splice(to, 0, ...next.splice(from, 1));
  return next;
}

export const without = <T>(all: readonly T[], at: number): T[] => all.filter((_, index) => index !== at);

export const inserted = <T>(all: readonly T[], at: number, one: T): T[] => [...all.slice(0, at), one, ...all.slice(at)];

const replaced = <T>(all: readonly T[], at: number, change: (one: T) => T): T[] =>
  all.map((one, index) => (index === at ? change(one) : one));

export const withGroup = (checklist: Checklist, g: number, change: (group: Group) => Group): Checklist => ({
  ...checklist,
  groups: replaced(checklist.groups, g, change),
});

export const withList = (checklist: Checklist, g: number, l: number, change: (list: List) => List): Checklist =>
  withGroup(checklist, g, (group) => ({ ...group, lists: replaced(group.lists, l, change) }));

export const withItem = (
  checklist: Checklist,
  g: number,
  l: number,
  i: number,
  change: (item: Item) => Item,
): Checklist => withList(checklist, g, l, (list) => ({ ...list, items: replaced(list.items, i, change) }));

/**
 * A list moved one place up or down. Past the edge of its group it goes to the neighbouring group.
 * Returns the checklist and where the list is now, or null when there is nowhere to go.
 */
export function listMoved(
  checklist: Checklist,
  g: number,
  l: number,
  by: -1 | 1,
): { checklist: Checklist; g: number; l: number } | null {
  const lists = checklist.groups[g]!.lists;
  const to = l + by;
  if (to >= 0 && to < lists.length) {
    return { checklist: withGroup(checklist, g, (group) => ({ ...group, lists: moved(lists, l, to) })), g, l: to };
  }
  const neighbour = checklist.groups[g + by];
  if (!neighbour) return null;
  const at = by < 0 ? neighbour.lists.length : 0;
  const taken = withGroup(checklist, g, (group) => ({ ...group, lists: without(lists, l) }));
  return {
    checklist: withGroup(taken, g + by, (group) => ({ ...group, lists: inserted(group.lists, at, lists[l]!) })),
    g: g + by,
    l: at,
  };
}

/** What a line reads on one variant: `null` for no such line there, `undefined` or nothing in it for the same. */
export function withVariant(item: Item, variant: string, own: ItemVariant | null | undefined): Item {
  const { variants, ...rest } = item;
  const others = Object.entries(variants ?? {}).filter(([id]) => id !== variant);
  const kept = own === null || own?.item || own?.action;
  const next = kept ? [...others, [variant, own] as const] : others;
  return next.length ? { ...rest, variants: Object.fromEntries(next) } : rest;
}

export function slug(title: string): string {
  return title
    .toLowerCase()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');
}

/** `wanted`, or `wanted-2`, `wanted-3`... while another has it. */
export function freshId(wanted: string, taken: readonly string[]): string {
  let id = wanted;
  for (let n = 2; taken.includes(id); n++) id = `${wanted}-${n}`;
  return id;
}
