/** One fit of an aircraft whose checklist lines differ: a panel, an engine, a float kit. */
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
  /** How or why, read on request. */
  detail?: string;
  /** A labelled difference from the POH or another source. */
  note?: string;
  /** By variant id: what the line reads there, or null where that variant has no such line. */
  variants?: Record<string, ItemVariant | null>;
}

export interface List {
  /** Part of the list's address and of its marks' keys, so it outlives a change of title. */
  id: string;
  title: string;
  when?: string;
  why?: string;
  items: Item[];
}

export interface Group {
  id: string;
  title: string;
  lists: List[];
}

export interface Checklist {
  id: string;
  title: string;
  summary: string;
  source?: string;
  rules?: string[];
  groups: Group[];
}
