import { Checklist, Group, Item, ItemVariant, List } from '../../checklist';

const isRecord = (value: unknown): value is Record<string, unknown> =>
  typeof value === 'object' && value !== null && !Array.isArray(value);
const text = (value: unknown): string => (typeof value === 'string' ? value.trim() : '');
const list = (value: unknown): unknown[] => (Array.isArray(value) ? value : []);

/**
 * A checklist read from anything: a file, storage, or the editor's working copy. Texts are trimmed, what is
 * empty is left out, and keys come in the order the library's files have them, so two checklists that read the
 * same are the same text. Null when it is no checklist at all.
 */
export function read(value: unknown): Checklist | null {
  if (!isRecord(value) || !Array.isArray(value['groups'])) return null;
  const source = text(value['source']);
  const rules = list(value['rules']).map(text).filter(Boolean);
  return {
    id: text(value['id']),
    title: text(value['title']),
    summary: text(value['summary']),
    ...(source ? { source } : {}),
    ...(rules.length ? { rules } : {}),
    groups: value['groups'].filter(isRecord).map(readGroup),
  };
}

function readGroup(value: Record<string, unknown>): Group {
  return {
    id: text(value['id']),
    title: text(value['title']),
    lists: list(value['lists']).filter(isRecord).map(readList),
  };
}

function readList(value: Record<string, unknown>): List {
  const when = text(value['when']);
  const why = text(value['why']);
  return {
    id: text(value['id']),
    title: text(value['title']),
    ...(when ? { when } : {}),
    ...(why ? { why } : {}),
    items: list(value['items'])
      .filter(isRecord)
      .map(readItem)
      // A line just added and never written.
      .filter((row) => row.item || row.action),
  };
}

function readItem(value: Record<string, unknown>): Item {
  const detail = text(value['detail']);
  const note = text(value['note']);
  const variants: Record<string, ItemVariant | null> = {};
  for (const [id, own] of Object.entries(isRecord(value['variants']) ? value['variants'] : {})) {
    if (own === null) variants[id] = null;
    if (!isRecord(own)) continue;
    const item = text(own['item']);
    const action = text(own['action']);
    if (item || action) variants[id] = { ...(item ? { item } : {}), ...(action ? { action } : {}) };
  }
  return {
    item: text(value['item']),
    action: text(value['action']),
    ...(detail ? { detail } : {}),
    ...(note ? { note } : {}),
    ...(Object.keys(variants).length ? { variants } : {}),
  };
}

export const tidy = (checklist: Checklist): Checklist => read(checklist)!;

export const same = (one: Checklist, other: Checklist): boolean =>
  JSON.stringify(tidy(one)) === JSON.stringify(tidy(other));

/** Short and stable for one wording of a checklist: enough to tell that the original was changed under an edit. */
export function fingerprint(checklist: Checklist): string {
  let hash = 2166136261;
  for (const char of JSON.stringify(tidy(checklist))) hash = Math.imul(hash ^ char.codePointAt(0)!, 16777619);
  return (hash >>> 0).toString(36);
}
