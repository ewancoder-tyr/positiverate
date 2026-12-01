import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { LIBRARY } from './library';

const ID = /^[a-z0-9]+(-[a-z0-9]+)*$/;
const FOLDER = join(process.cwd(), 'library');
const unique = (ids: string[]) => new Set(ids).size === ids.length;

describe('the library', () => {
  it('offers every aircraft folder, and every checklist file in it', () => {
    const folders = readdirSync(FOLDER).sort();
    expect(LIBRARY.map((aircraft) => aircraft.id).sort()).toEqual(folders);

    for (const aircraft of LIBRARY) {
      const files = readdirSync(join(FOLDER, aircraft.id))
        .filter((file) => file !== 'aircraft.json')
        .map((file) => file.replace(/\.json$/, ''));
      const listed = (
        JSON.parse(readFileSync(join(FOLDER, aircraft.id, 'aircraft.json'), 'utf8')) as { checklists: string[] }
      ).checklists;

      expect(aircraft.checklists.map((checklist) => checklist.id)).toEqual(listed);
      expect([...listed].sort()).toEqual(files.sort());
    }
  });

  // Ids are parts of addresses that other sites link to, and of the keys of the marks.
  it('names everything by an id that can stand in an address, once', () => {
    expect(unique(LIBRARY.map((aircraft) => aircraft.id))).toBe(true);
    for (const aircraft of LIBRARY) {
      expect(aircraft.id).toMatch(ID);
      expect(unique((aircraft.variants ?? []).map((variant) => variant.id))).toBe(true);
      for (const checklist of aircraft.checklists) {
        const where = `${aircraft.id}/${checklist.id}`;
        const lists = checklist.groups.flatMap((group) => group.lists);
        expect(checklist.id, where).toMatch(ID);
        expect(unique(checklist.groups.map((group) => group.id)), `${where}: group ids`).toBe(true);
        expect(unique(lists.map((list) => list.id)), `${where}: list ids`).toBe(true);
        for (const one of [...checklist.groups, ...lists]) expect(one.id, where).toMatch(ID);
      }
    }
  });

  it('has no empty list and no line without an item and an action', () => {
    for (const aircraft of LIBRARY) {
      for (const checklist of aircraft.checklists) {
        for (const list of checklist.groups.flatMap((group) => group.lists)) {
          const where = `${aircraft.id}/${checklist.id}/${list.id}`;
          expect(list.items.length, where).toBeGreaterThan(0);
          for (const row of list.items) {
            expect(row.item.trim(), where).not.toBe('');
            expect(row.action.trim(), `${where}: ${row.item}`).not.toBe('');
          }
        }
      }
    }
  });

  it('words a line only for variants the aircraft has', () => {
    for (const aircraft of LIBRARY) {
      const known = (aircraft.variants ?? []).map((variant) => variant.id);
      for (const checklist of aircraft.checklists) {
        for (const row of checklist.groups.flatMap((group) => group.lists).flatMap((list) => list.items)) {
          for (const variant of Object.keys(row.variants ?? {})) {
            expect(known, `${aircraft.id}/${checklist.id}: ${row.item}`).toContain(variant);
          }
        }
      }
    }
  });
});
