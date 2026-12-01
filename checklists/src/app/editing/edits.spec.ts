import { TestBed } from '@angular/core/testing';
import { LIBRARY } from '../library';
import { Edits } from './edits';

const AIRCRAFT = LIBRARY[0]!;
const BUILT_IN = AIRCRAFT.checklists[0]!;
const MINE = { ...BUILT_IN, title: 'Mine' };
const KEY = 'checklists.edits.v1';

function edits(): Edits {
  TestBed.resetTestingModule();
  return TestBed.inject(Edits);
}

describe('Edits', () => {
  beforeEach(() => localStorage.clear());

  it('shows the checklist the app came with until it is edited', () => {
    const all = edits();
    expect(all.of(AIRCRAFT.id, BUILT_IN)).toBe(BUILT_IN);
    expect(all.edited(AIRCRAFT.id, BUILT_IN)).toBe(false);
  });

  it('keeps an edit across a closed app', () => {
    edits().keep(AIRCRAFT.id, BUILT_IN, MINE);
    const all = edits();
    expect(all.of(AIRCRAFT.id, BUILT_IN).title).toBe('Mine');
    expect(all.edited(AIRCRAFT.id, BUILT_IN)).toBe(true);
    expect(all.outdated(AIRCRAFT.id, BUILT_IN)).toBe(false);
  });

  it('goes back to the original', () => {
    const all = edits();
    all.keep(AIRCRAFT.id, BUILT_IN, MINE);
    all.reset(AIRCRAFT.id, BUILT_IN.id);
    expect(all.of(AIRCRAFT.id, BUILT_IN)).toBe(BUILT_IN);
    expect(edits().edited(AIRCRAFT.id, BUILT_IN)).toBe(false);
  });

  it('does not call an edit one that reads as the original', () => {
    const all = edits();
    all.keep(AIRCRAFT.id, BUILT_IN, { ...BUILT_IN, title: ` ${BUILT_IN.title} ` });
    expect(all.edited(AIRCRAFT.id, BUILT_IN)).toBe(false);
  });

  it('says when the original was changed under an edit', () => {
    const all = edits();
    all.keep(AIRCRAFT.id, BUILT_IN, MINE);
    const updated = { ...BUILT_IN, summary: 'Reworded by an update.' };
    expect(all.of(AIRCRAFT.id, updated).title).toBe('Mine');
    expect(all.outdated(AIRCRAFT.id, updated)).toBe(true);
  });

  // An edit saved as the default must not return as an edit when the default changes again.
  it('forgets a stored copy that reads as the original, or is of no checklist it has', () => {
    const key = `${AIRCRAFT.id}/${BUILT_IN.id}`;
    localStorage.setItem(
      KEY,
      JSON.stringify({ [key]: { checklist: BUILT_IN, base: 'x' }, 'c172s/gone': { checklist: MINE, base: 'x' } }),
    );
    edits();
    expect(JSON.parse(localStorage.getItem(KEY)!)).toEqual({});
  });

  it('starts empty over storage it cannot read', () => {
    localStorage.setItem(KEY, '{nonsense');
    expect(edits().of(AIRCRAFT.id, BUILT_IN)).toBe(BUILT_IN);
  });
});
