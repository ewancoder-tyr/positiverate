import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { Checklist } from './checklist';
import { ChecklistBoard } from './checklist-board';

const CHECKLIST: Checklist = {
  id: 'test',
  groups: [
    {
      id: 'on-ground',
      title: 'On ground',
      lists: [
        {
          id: 'setup',
          title: 'Setup',
          items: [
            { item: 'Brakes', action: 'SET' },
            { item: 'Standby battery', action: 'ARM', variants: { steam: null } },
            { item: 'Avionics', action: 'OFF', variants: { steam: { item: 'Avionics master' } } },
          ],
        },
        { id: 'start', title: 'Start', items: [{ item: 'Mixture', action: 'RICH' }] },
        { id: 'glass', title: 'Glass', items: [{ item: 'PFD', action: 'CHECK', variants: { steam: null } }] },
      ],
    },
    { id: 'displays', title: 'Displays', lists: [{ id: 'mfd', title: 'MFD', items: [{ item: 'MFD', action: 'CHECK', variants: { steam: null } }] }] },
  ],
};

@Component({ imports: [ChecklistBoard], template: `<app-checklist-board [checklist]="checklist" [variant]="variant()" />` })
class Host {
  checklist = CHECKLIST;
  variant = signal('steam');
}

async function show() {
  const fixture = TestBed.createComponent(Host);
  await fixture.whenStable();
  const el: HTMLElement = fixture.nativeElement;
  const press = async (text: string) => {
    [...el.querySelectorAll('button')].find((b) => b.textContent?.includes(text))!.click();
    await fixture.whenStable();
  };
  const checked = () => [...el.querySelectorAll('.item')].map((b) => b.getAttribute('aria-checked'));
  const variant = async (id: string) => {
    fixture.componentInstance.variant.set(id);
    await fixture.whenStable();
  };
  return { el, press, checked, variant };
}

describe('ChecklistBoard', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.resetTestingModule();
  });

  it('marks a line on a click and takes the mark off on the next', async () => {
    const board = await show();
    expect(board.checked()).toEqual(['false', 'false', 'false']);
    expect(board.el.querySelector('.tally')).toBeNull();
    await board.press('Brakes');
    expect(board.checked()).toEqual(['true', 'false', 'false']);
    expect(board.el.querySelector('.progress')?.textContent).toBe('1/2');
    expect(board.el.querySelector('.tally')?.textContent).toContain('1 of 3 checked');
    await board.press('Brakes');
    expect(board.checked()).toEqual(['false', 'false', 'false']);
    expect(board.el.querySelector('.tally')).toBeNull();
  });

  it('shows a line as the variant reads it, and leaves out what the variant lacks', async () => {
    const board = await show();
    const read = () => [...board.el.querySelectorAll('.item .line > span:first-child')].map((line) => line.textContent);
    expect(read()).toEqual(['Brakes', 'Avionics master', 'Mixture']);
    expect([...board.el.querySelectorAll('h2, h3')].map((title) => title.textContent?.trim())).toEqual(['On ground', 'Setup', 'Start']);
    await board.variant('g1000');
    expect(read()).toEqual(['Brakes', 'Standby battery', 'Avionics', 'Mixture', 'PFD', 'MFD']);
  });

  it('keeps a mark on its line when the variant changes, and counts only lines that are shown', async () => {
    const board = await show();
    await board.variant('g1000');
    await board.press('Standby battery');
    await board.press('Avionics');
    expect(board.el.querySelector('.tally')?.textContent).toContain('2 of 6 checked');
    await board.variant('steam');
    expect(board.checked()).toEqual(['false', 'true', 'false']);
    expect(board.el.querySelector('.progress')?.textContent).toBe('1/2');
    expect(board.el.querySelector('.tally')?.textContent).toContain('1 of 3 checked');
  });

  it('resets one list, and clears everything', async () => {
    const board = await show();
    await board.press('Brakes');
    await board.press('Avionics');
    await board.press('Mixture');
    expect(board.el.querySelectorAll('.check-list.complete')).toHaveLength(2);
    await board.press('Reset');
    expect(board.checked()).toEqual(['false', 'false', 'true']);
    await board.press('Clear all');
    expect(board.checked()).toEqual(['false', 'false', 'false']);
  });

  it('folds a list when its last line is marked, and its title opens and folds it', async () => {
    const board = await show();
    const folded = () => [...board.el.querySelectorAll('.check-list')].map((l) => l.classList.contains('folded'));
    expect(board.el.querySelector('.fold')).toBeNull();
    await board.press('Mixture');
    expect(folded()).toEqual([false, true]);
    await board.press('Start');
    expect(folded()).toEqual([false, false]);
    await board.press('Start');
    expect(folded()).toEqual([false, true]);
    await board.press('Start');
    await board.press('Mixture');
    expect(board.el.querySelector('.fold')).toBeNull();
    await board.press('Mixture');
    expect(folded()).toEqual([false, true]);
  });

  it('keeps the marks through a reload', async () => {
    await (await show()).press('Mixture');
    TestBed.resetTestingModule();
    expect((await show()).checked()).toEqual(['false', 'false', 'true']);
  });
});
