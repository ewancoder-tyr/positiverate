import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { FlyPipService } from '../fly-pip.service';
import { OverlayTab } from '../overlay-tab.service';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { OverlayPage } from './overlay.page';

const syllabus = realSyllabus();

/** The overlay without a browser to float it: what was asked of it. */
class FakePip {
  readonly on = signal(false);
  readonly canAsk = true;
  shown: (string | undefined)[] = [];
  open(lesson?: string) {
    this.shown.push(lesson);
    this.on.set(true);
    return Promise.resolve();
  }
  show(lesson?: string) {
    this.shown.push(lesson);
  }
  close() {
    this.on.set(false);
  }
}

class FakeTabs {
  readonly lesson = signal<string | undefined>(undefined);
  held: boolean[] = [];
  hold(on: boolean) {
    this.held.push(on);
  }
}

async function show(id?: string) {
  const pip = new FakePip();
  const tabs = new FakeTabs();
  const page = await showPage(OverlayPage, {
    syllabus,
    inputs: id ? { id } : {},
    prepare: () => TestBed.overrideProvider(FlyPipService, { useValue: pip }).overrideProvider(OverlayTab, { useValue: tabs }),
  });
  return { page, pip, tabs };
}

describe('OverlayPage', () => {
  it('explains what the tab is for before anything floats', async () => {
    const { page, tabs } = await show();
    expect(page.texts('h1')).toEqual(['Keep the overlay through reloads']);
    expect(page.texts('ol li')).toHaveLength(3);
    expect(tabs.held).toEqual([false]);
  });

  it('floats the overlay for the lesson it was opened from, tells the other tabs, and says to keep the tab open', async () => {
    const { page, pip, tabs } = await show('takeoff');
    await page.click('Float the overlay');
    expect(pip.shown[0]).toBe('takeoff');
    expect(tabs.held).toEqual([false, true]);
    expect(page.texts('h1')).toEqual(['The overlay is on. Keep this tab open.']);
    expect(document.title).toContain('keep this tab open');
  });

  it('follows the lesson opened in another tab, and lets go when the overlay is closed', async () => {
    const { page, pip, tabs } = await show('takeoff');
    await page.click('Float the overlay');
    tabs.lesson.set('level-turn');
    await page.settle();
    expect(pip.shown.at(-1)).toBe('level-turn');
    await page.click('Close the overlay');
    expect(tabs.held.at(-1)).toBe(false);
    expect(page.texts('h1')).toEqual(['Keep the overlay through reloads']);
  });
});
