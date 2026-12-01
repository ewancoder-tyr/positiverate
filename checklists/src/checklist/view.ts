import { Checklist, List } from './model';

export interface LineView {
  key: string;
  item: string;
  action: string;
  detail?: string;
  note?: string;
  done: boolean;
}

export interface ListView {
  id: string;
  title: string;
  when?: string;
  why?: string;
  lines: LineView[];
  checked: number;
  complete: boolean;
}

export interface GroupView {
  id: string;
  title: string;
  lists: ListView[];
  complete: number;
}

/**
 * A checklist as one variant of the aircraft reads it, with what is marked.
 * A line's key holds its place among all the list's items, so its mark stays with it when the variant changes.
 */
export function view(
  checklist: Checklist,
  scope: string,
  variant: string | undefined,
  marked: (key: string) => boolean,
): GroupView[] {
  return checklist.groups.map((group) => {
    const lists = group.lists.map((list) => listView(list, `${scope}/${list.id}/`, variant, marked));
    return { id: group.id, title: group.title, lists, complete: lists.filter((list) => list.complete).length };
  });
}

function listView(
  list: List,
  listKey: string,
  variant: string | undefined,
  marked: (key: string) => boolean,
): ListView {
  const lines: LineView[] = [];
  list.items.forEach((row, index) => {
    const own = variant === undefined ? undefined : row.variants?.[variant];
    if (own === null) return;
    const key = listKey + index;
    lines.push({
      key,
      item: own?.item ?? row.item,
      action: own?.action ?? row.action,
      ...(row.detail === undefined ? {} : { detail: row.detail }),
      ...(row.note === undefined ? {} : { note: row.note }),
      done: marked(key),
    });
  });
  const checked = lines.filter((line) => line.done).length;
  return {
    id: list.id,
    title: list.title,
    ...(list.when === undefined ? {} : { when: list.when }),
    ...(list.why === undefined ? {} : { why: list.why }),
    lines,
    checked,
    // A list with no line on this variant is never something left to do.
    complete: checked === lines.length,
  };
}

export interface Progress {
  checked: number;
  total: number;
}

export function progress(groups: GroupView[]): Progress {
  let checked = 0;
  let total = 0;
  for (const group of groups) {
    for (const list of group.lists) {
      checked += list.checked;
      total += list.lines.length;
    }
  }
  return { checked, total };
}

/** The list to run after `from`: the next one with something left, looking onward first and then from the top. */
export function nextIncomplete(groups: GroupView[], from?: string): string | null {
  const lists = groups.flatMap((group) => group.lists).filter((list) => list.lines.length > 0);
  const start = lists.findIndex((list) => list.id === from) + 1;
  const next = [...lists.slice(start), ...lists.slice(0, start)].find((list) => !list.complete);
  return next?.id ?? null;
}
