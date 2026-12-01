import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { Checklist } from '../../checklist';
import { LIBRARY } from '../library';
import { fingerprint, read, same, tidy } from './tidy';

const CHECKLIST: Checklist = {
  id: 'quick',
  title: 'Quick',
  summary: 'Short.',
  groups: [{ id: 'ground', title: 'Ground', lists: [{ id: 'start', title: 'Start', items: [] }] }],
};
const withItems = (items: unknown[]): unknown => ({
  ...CHECKLIST,
  groups: [{ id: 'ground', title: 'Ground', lists: [{ id: 'start', title: 'Start', items }] }],
});
const items = (checklist: Checklist | null) => checklist!.groups[0]!.lists[0]!.items;

describe('tidy', () => {
  // Saving a checklist as the default rewrites its file: an untouched one must come out as it went in.
  it('leaves every checklist of the library as its file has it', () => {
    for (const aircraft of LIBRARY) {
      for (const checklist of aircraft.checklists) {
        const file = readFileSync(join(process.cwd(), 'library', aircraft.id, `${checklist.id}.json`), 'utf8');
        expect(JSON.stringify(tidy(checklist)), `${aircraft.id}/${checklist.id}`).toBe(
          JSON.stringify(JSON.parse(file)),
        );
      }
    }
  });

  it('reads nothing out of what is no checklist', () => {
    expect(read(null)).toBeNull();
    expect(read('quick')).toBeNull();
    expect(read({ id: 'quick', title: 'Quick' })).toBeNull();
  });

  it('trims texts and leaves out what is empty', () => {
    const tidied = read({ ...CHECKLIST, title: ' Quick ', source: ' ', rules: ['', ' Call out. '] });
    expect(tidied).toEqual({ ...CHECKLIST, rules: ['Call out.'] });
  });

  it('drops a line never written, and keeps a half-written one', () => {
    const rows = items(
      read(
        withItems([
          { item: '', action: ' ' },
          { item: 'Brakes', action: '' },
        ]),
      ),
    );
    expect(rows).toEqual([{ item: 'Brakes', action: '' }]);
  });

  it('keeps a variant without the line, and drops one that reads the same', () => {
    const variants = { steam: null, g1000: { item: ' ' }, floats: { action: 'UP' } };
    const rows = items(read(withItems([{ item: 'Gear', action: 'DOWN', variants }])));
    expect(rows[0]!.variants).toEqual({ steam: null, floats: { action: 'UP' } });
  });

  it('tells two wordings apart, and nothing else', () => {
    const spaced = { ...CHECKLIST, title: 'Quick ', source: '' };
    expect(same(CHECKLIST, spaced)).toBe(true);
    expect(fingerprint(CHECKLIST)).toBe(fingerprint(spaced));
    expect(same(CHECKLIST, { ...CHECKLIST, title: 'Short' })).toBe(false);
    expect(fingerprint(CHECKLIST)).not.toBe(fingerprint({ ...CHECKLIST, title: 'Short' }));
  });
});
