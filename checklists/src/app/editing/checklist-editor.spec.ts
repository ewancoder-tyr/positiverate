import { TestBed } from '@angular/core/testing';
import { Checklist } from '../../checklist';
import { ChecklistEditor } from './checklist-editor';

const CHECKLIST: Checklist = {
  id: 'quick',
  title: 'Quick',
  summary: '',
  groups: [
    {
      id: 'ground',
      title: 'On ground',
      lists: [
        {
          id: 'start',
          title: 'Start',
          items: [
            { item: 'Standby battery', action: 'ARM' },
            { item: 'Beacon', action: 'ON' },
          ],
        },
      ],
    },
  ],
};

/** The editor with a host that keeps what it gives, as the page does. */
async function editor() {
  TestBed.resetTestingModule();
  const fixture = TestBed.createComponent(ChecklistEditor);
  let now = CHECKLIST;
  fixture.componentRef.setInput('checklist', CHECKLIST);
  fixture.componentRef.setInput('original', CHECKLIST);
  fixture.componentRef.setInput('variants', [{ id: 'steam', label: 'Steam gauges' }]);
  fixture.componentInstance.changed.subscribe((next) => {
    now = next;
    fixture.componentRef.setInput('checklist', next);
  });
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const all = <T extends HTMLElement = HTMLElement>(selector: string) => [...root.querySelectorAll<T>(selector)];
  const press = async (selector: string, index = 0) => {
    all(selector)[index]!.click();
    await fixture.whenStable();
  };
  const pressNamed = async (name: string) => {
    all('button')
      .find((button) => button.textContent.trim() === name)!
      .click();
    await fixture.whenStable();
  };
  const write = async (selector: string, value: string, index = 0) => {
    const field = all<HTMLInputElement>(selector)[index]!;
    field.value = value;
    field.dispatchEvent(new Event('change'));
    await fixture.whenStable();
  };
  const lists = () => now.groups.flatMap((group) => group.lists);
  return { all, press, pressNamed, write, lists, now: () => now };
}

describe('ChecklistEditor', () => {
  it('rewords a line', async () => {
    const { press, write, lists } = await editor();
    await press('.name');
    await write('.lines .action', 'TEST  and\nARM');
    expect(lists()[0]!.items[0]).toEqual({ item: 'Standby battery', action: 'TEST and ARM' });
  });

  it('adds a line below another, moves it, and deletes it', async () => {
    const { press, pressNamed, write, lists } = await editor();
    const items = () => lists()[0]!.items.map((row) => row.item);
    await press('.name');
    await press('.more');
    await pressNamed('Add below');
    await write('.lines .item', 'Master', 1);
    expect(items()).toEqual(['Standby battery', 'Master', 'Beacon']);
    await press('.more', 1);
    await pressNamed('↓ Down');
    expect(items()).toEqual(['Standby battery', 'Beacon', 'Master']);
    await pressNamed('Delete');
    expect(items()).toEqual(['Standby battery', 'Beacon']);
  });

  it('takes a line off one variant, and words it there', async () => {
    const { press, write, lists } = await editor();
    await press('.name');
    await press('.more');
    await write('fieldset .item', 'Standby battery switch');
    expect(lists()[0]!.items[0]!.variants).toEqual({ steam: { item: 'Standby battery switch' } });
    await press('.tick input');
    expect(lists()[0]!.items[0]!.variants).toEqual({ steam: null });
  });

  // An id of the library is part of addresses other sites link to.
  it('keeps the id of a list the app came with, and names a new one after its title', async () => {
    const { pressNamed, write, lists } = await editor();
    await pressNamed('Add list');
    await write('.list.open .sheet input', 'Start');
    expect(lists().map((list) => list.id)).toEqual(['start', 'start-2']);
    await write('.list.open .sheet input', 'Taxi out');
    expect(lists().map((list) => list.id)).toEqual(['start', 'taxi-out']);
    await pressNamed('Delete list');
    expect(lists().map((list) => list.id)).toEqual(['start']);
  });

  it('keeps the id of a retitled list of the library', async () => {
    const { press, write, lists } = await editor();
    await press('.name');
    await write('.list.open .sheet input', 'Engine start');
    expect(lists()[0]).toMatchObject({ id: 'start', title: 'Engine start' });
  });

  it('writes the rules one per line', async () => {
    const { write, now } = await editor();
    await write('.sheet textarea', 'Call out every item.\n\nTouch what you check.');
    expect(now().rules).toEqual(['Call out every item.', 'Touch what you check.']);
  });
});
