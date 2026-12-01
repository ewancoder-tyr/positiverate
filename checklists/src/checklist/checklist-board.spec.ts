import { TestBed } from '@angular/core/testing';
import { ChecklistBoard } from './checklist-board';
import { Checklist } from './model';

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
          why: 'Warns anyone nearby.',
          items: [
            { item: 'Standby battery', action: 'ARM', variants: { steam: null } },
            { item: 'Beacon', action: 'ON', detail: 'The flashing red light.' },
          ],
        },
        { id: 'taxi', title: 'Taxi', items: [{ item: 'Brakes', action: 'CHECK' }] },
      ],
    },
  ],
};

async function board(inputs: Record<string, unknown> = {}) {
  localStorage.clear();
  TestBed.resetTestingModule();
  // The board scrolls to the list it opens; jsdom has no layout to scroll.
  Element.prototype.scrollIntoView = () => undefined;
  const fixture = TestBed.createComponent(ChecklistBoard);
  fixture.componentRef.setInput('checklist', CHECKLIST);
  fixture.componentRef.setInput('scope', 'c172s/quick');
  for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
  await fixture.whenStable();
  const root = fixture.nativeElement as HTMLElement;
  const all = (selector: string) => [...root.querySelectorAll<HTMLElement>(selector)];
  const text = (selector: string) => all(selector).map((el) => el.textContent.trim());
  const press = async (selector: string, index = 0) => {
    all(selector)[index]!.click();
    await fixture.whenStable();
  };
  return { fixture, all, text, press };
}

describe('ChecklistBoard', () => {
  it('opens the first list with something left, and only that one', async () => {
    const { text } = await board();

    expect(text('.list.open .name')).toEqual(['Start']);
    expect(text('.item')).toEqual(['Standby battery', 'Beacon']);
  });

  it('opens the list the address names', async () => {
    const { text } = await board({ focus: 'taxi' });

    expect(text('.list.open .name')).toEqual(['Taxi']);
  });

  it('folds a list at its last mark and opens the next', async () => {
    const { text, press } = await board();

    await press('.line', 0);
    expect(text('.list.open .name')).toEqual(['Start']);
    expect(text('.list.open .count')).toEqual(['1/2']);

    await press('.line', 1);
    expect(text('.list.open .name')).toEqual(['Taxi']);
    expect(text('.list.complete .name')).toEqual(['Start']);
  });

  it('leaves out the lines the variant does not have', async () => {
    const { text, press } = await board({ variant: 'steam' });

    expect(text('.item')).toEqual(['Beacon']);

    await press('.line');
    expect(text('.list.open .name')).toEqual(['Taxi']);
  });

  it('checks a whole list, and resets it', async () => {
    const { text, press, all } = await board();

    await press('.list-actions button');
    expect(text('.tally span')).toEqual(['2 of 3 checked']);

    await press('.list-head', 0);
    await press('.list-actions button');
    expect(all('.tally')).toEqual([]);
  });

  it('tells how and why of a line when asked, and of every line with details on', async () => {
    const { fixture, text, press, all } = await board();

    expect(all('.about')).toEqual([]);
    await press('.more');
    expect(text('.about')).toEqual(['The flashing red light.']);

    fixture.componentRef.setInput('details', true);
    await fixture.whenStable();
    expect(text('.why')).toEqual(['Warns anyone nearby.']);
    expect(all('.more')).toEqual([]);
  });

  it('resets everything only at the second tap', async () => {
    const { text, press, all } = await board();
    await press('.line');

    await press('.tally button');
    expect(text('.tally button')).toEqual(['Tap again to reset']);

    await press('.tally button');
    expect(all('.tally')).toEqual([]);
    expect(text('.list.open .name')).toEqual(['Start']);
  });

  it('folds a group away', async () => {
    const { press, all } = await board();

    await press('.group-head');
    expect(all('.list')).toEqual([]);
  });
});
