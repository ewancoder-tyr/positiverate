// The checklists app's format (checklists/docs/format.md), so a checklist written there is shown as it is.

/** One fit of the aircraft whose checklist lines differ: a panel, an engine, floats. */
export interface Variant {
  id: string;
  label: string;
}

/** What a line reads on one variant, where that differs. */
export interface ItemVariant {
  item?: string;
  action?: string;
}

export interface Item {
  item: string;
  action: string;
  /** How or why, shown under the line. */
  detail?: string;
  /** A labelled difference from the POH or another source. */
  note?: string;
  /** By variant id: what the line reads there, or null where that variant has no such line. */
  variants?: Record<string, ItemVariant | null>;
}

export interface List {
  /** Part of its marks' keys, so they outlive a change of title. */
  id: string;
  title: string;
  when?: string;
  /** Shown on screen, left off the printed copy. */
  why?: string;
  items: Item[];
}

export interface Group {
  id: string;
  title: string;
  lists: List[];
}

/** Its id keeps its marks apart from other checklists'. */
export interface Checklist {
  id: string;
  groups: Group[];
}

export interface Line {
  key: string;
  item: string;
  action: string;
  detail?: string;
  note?: string;
}

/**
 * A list's lines as one variant reads them. A line's key holds its place among all the list's items,
 * so its mark stays with it when the variant changes.
 */
export function lines(list: List, listKey: string, variant: string | undefined): Line[] {
  return list.items.flatMap((row, index) => {
    const own = variant === undefined ? undefined : row.variants?.[variant];
    if (own === null) return [];
    return [{ key: listKey + index, item: own?.item ?? row.item, action: own?.action ?? row.action, detail: row.detail, note: row.note }];
  });
}

/** True where lines carry how and why, which want wider columns. */
export const detailed = (checklist: Checklist): boolean =>
  checklist.groups.some((group) => group.lists.some((list) => list.items.some((row) => row.detail !== undefined)));
