import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { ChecklistSet } from './checklist';
import { ChecklistBoard } from './checklist-board';

const SET: ChecklistSet = {
  id: 'test',
  sections: [
    {
      title: 'On ground',
      lists: [
        { title: 'Setup', items: [{ item: 'Brakes', action: 'SET' }, { item: 'Avionics', action: 'OFF', steamItem: 'Avionics master' }] },
        { title: 'Start', items: [{ item: 'Mixture', action: 'RICH' }] },
      ],
    },
  ],
};

@Component({ imports: [ChecklistBoard], template: `<app-checklist-board [set]="set" />` })
class Host {
  set = SET;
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
  return { el, press, checked };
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

  it('marks both panels of a line that differs as one', async () => {
    const board = await show();
    await board.press('Avionics master');
    expect(board.checked()).toEqual(['false', 'true', 'false']);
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
