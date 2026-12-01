import { Checklist, Variant } from '../../checklist';
import { ID } from './changes';
import { tidy } from './tidy';

/** What keeps a checklist out of the library, in words for its editor. The library's own test checks the same. */
export function problems(checklist: Checklist, variants: readonly Variant[]): string[] {
  const found: string[] = [];
  const { title, groups } = tidy(checklist);
  const lists = groups.flatMap((group) => group.lists);
  if (!title) found.push('The checklist has no title.');

  groups.forEach((group, index) => {
    if (!group.title) found.push(`Group ${index + 1} has no title.`);
  });
  for (const [kind, all] of [
    ['group', groups],
    ['list', lists],
  ] as const) {
    const ids = all.map((one) => one.id);
    for (const id of new Set(ids)) {
      if (!ID.test(id)) found.push(`The ${kind} id "${id}" cannot stand in an address.`);
      if (ids.indexOf(id) !== ids.lastIndexOf(id)) found.push(`Two ${kind}s have the id "${id}".`);
    }
  }

  for (const list of lists) {
    const name = list.title || 'A list without a title';
    if (!list.title) found.push('A list has no title.');
    if (!list.items.length) found.push(`${name}: no lines.`);
    list.items.forEach((row, index) => {
      if (!row.item) found.push(`${name}: line ${index + 1} has no item.`);
      if (!row.action) found.push(`${name}: line ${index + 1} has no action.`);
      for (const id of Object.keys(row.variants ?? {})) {
        if (!variants.some((variant) => variant.id === id)) {
          found.push(`${name}: line ${index + 1} is worded for "${id}", which this aircraft does not have.`);
        }
      }
    });
  }
  return found;
}
