export interface ChecklistItem {
  item: string;
  action: string;
  /** Different name on the steam-gauge panel. */
  steamItem?: string;
  /** Different action on the steam-gauge panel. */
  steam?: string;
  /** How or why, shown under the line. */
  how?: string;
  /** A labelled difference from the POH or another source. */
  note?: string;
}

export interface Checklist {
  title: string;
  when?: string;
  /** Shown on screen, left off the printed copy. */
  why?: string;
  items: ChecklistItem[];
}

export interface ChecklistSection {
  title: string;
  lists: Checklist[];
}

/** Its id keeps its marks apart from other sets'. */
export interface ChecklistSet {
  id: string;
  sections: ChecklistSection[];
}

/** True where the steam-gauge panel differs from the G1000, so the line shows both. */
export const differs = (row: ChecklistItem): boolean => row.steam !== undefined || row.steamItem !== undefined;
