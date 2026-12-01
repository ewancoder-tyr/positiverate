import { Checklist, List } from '../../checklist';
import { freshId, inserted, listMoved, moved, slug, withVariant, without } from './changes';

const list = (id: string): List => ({ id, title: id, items: [] });
const CHECKLIST: Checklist = {
  id: 'quick',
  title: 'Quick',
  summary: '',
  groups: [
    { id: 'ground', title: 'Ground', lists: [list('start'), list('taxi')] },
    { id: 'air', title: 'Air', lists: [list('climb')] },
  ],
};
const ids = (checklist: Checklist) => checklist.groups.map((group) => group.lists.map((one) => one.id));

describe('changes', () => {
  it('moves, removes, and inserts by place', () => {
    expect(moved(['a', 'b', 'c'], 0, 2)).toEqual(['b', 'c', 'a']);
    expect(moved(['a', 'b'], 1, 2)).toEqual(['a', 'b']);
    expect(without(['a', 'b', 'c'], 1)).toEqual(['a', 'c']);
    expect(inserted(['a', 'c'], 1, 'b')).toEqual(['a', 'b', 'c']);
  });

  it('moves a list within its group', () => {
    const next = listMoved(CHECKLIST, 0, 0, 1)!;
    expect(ids(next.checklist)).toEqual([['taxi', 'start'], ['climb']]);
    expect([next.g, next.l]).toEqual([0, 1]);
  });

  it('moves a list past the edge of its group into the neighbouring one', () => {
    const down = listMoved(CHECKLIST, 0, 1, 1)!;
    expect(ids(down.checklist)).toEqual([['start'], ['taxi', 'climb']]);
    expect([down.g, down.l]).toEqual([1, 0]);
    const up = listMoved(CHECKLIST, 1, 0, -1)!;
    expect(ids(up.checklist)).toEqual([['start', 'taxi', 'climb'], []]);
    expect([up.g, up.l]).toEqual([0, 2]);
  });

  it('has nowhere to move a list past the first or the last group', () => {
    expect(listMoved(CHECKLIST, 0, 0, -1)).toBeNull();
    expect(listMoved(CHECKLIST, 1, 0, 1)).toBeNull();
  });

  it('words a line for one variant, and takes the wording back', () => {
    const row = { item: 'Avionics', action: 'OFF' };
    const worded = withVariant(row, 'steam', { item: 'Avionics master' });
    expect(worded.variants).toEqual({ steam: { item: 'Avionics master' } });
    expect(withVariant(worded, 'g1000', null).variants).toEqual({ steam: { item: 'Avionics master' }, g1000: null });
    expect(withVariant(worded, 'steam', { item: '', action: undefined })).toEqual(row);
    expect(withVariant(withVariant(row, 'steam', null), 'steam', undefined)).toEqual(row);
  });

  it('makes an id out of a title, once', () => {
    expect(slug(' Before engine start (cold) ')).toBe('before-engine-start-cold');
    expect(slug('!')).toBe('');
    expect(freshId('taxi', ['start'])).toBe('taxi');
    expect(freshId('taxi', ['taxi', 'taxi-2'])).toBe('taxi-3');
  });
});
