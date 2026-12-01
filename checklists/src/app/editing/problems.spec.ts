import { Checklist, Item } from '../../checklist';
import { LIBRARY } from '../library';
import { problems } from './problems';

const checklist = (items: Item[], title = 'Start'): Checklist => ({
  id: 'quick',
  title: 'Quick',
  summary: '',
  groups: [{ id: 'ground', title: 'Ground', lists: [{ id: 'start', title, items }] }],
});

describe('problems', () => {
  it('finds none in the library', () => {
    for (const aircraft of LIBRARY) {
      for (const one of aircraft.checklists) expect(problems(one, aircraft.variants ?? [])).toEqual([]);
    }
  });

  it('names a list with no lines and a line half written', () => {
    expect(problems(checklist([]), [])).toEqual(['Start: no lines.']);
    expect(problems(checklist([{ item: 'Brakes', action: '' }]), [])).toEqual(['Start: line 1 has no action.']);
  });

  it('names a missing title, an id used twice, and a variant the aircraft lacks', () => {
    const one = checklist([{ item: 'Gear', action: 'DOWN', variants: { floats: null } }], '');
    one.groups.push({ ...one.groups[0]!, lists: [] });
    expect(problems(one, [{ id: 'steam', label: 'Steam' }])).toEqual([
      'Two groups have the id "ground".',
      'A list has no title.',
      'A list without a title: line 1 is worded for "floats", which this aircraft does not have.',
    ]);
  });
});
