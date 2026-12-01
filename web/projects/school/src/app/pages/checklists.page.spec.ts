import { describe, expect, it, vi } from 'vitest';
import { madeUpCourse } from '../testing/syllabus-files.spec-helper';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { ChecklistsPage } from './checklists.page';

const syllabus = realSyllabus();
const [quick, full] = syllabus.checklists!.checklists;
const titles = (groups: { lists: { title: string }[] }[]) => groups.flatMap((g) => g.lists.map((l) => l.title));
const items = quick.groups.flatMap((g) => g.lists.flatMap((l) => l.items));

describe('ChecklistsPage', () => {
  it('opens on the quick checklist, as the first variant reads it', async () => {
    const page = await showPage(ChecklistsPage, { syllabus });
    expect(page.texts('.check-section h2')).toEqual(quick.groups.map((g) => g.title));
    expect(page.texts('.check-list h3')).toEqual(titles(quick.groups));
    expect(page.element.querySelector('.check-rules')).toBeNull();
    expect(page.texts('.item .line > span:first-child')).toEqual(items.map((i) => i.item));
  });

  it('switches to the full checklist, with the rules and how each item is done', async () => {
    const page = await showPage(ChecklistsPage, { syllabus });
    await page.click('Full');
    expect(page.texts('.check-list h3')).toEqual(titles(full.groups));
    expect(page.element.querySelector('.sheet')?.classList.contains('full')).toBe(true);
    expect(page.element.querySelector('.check-rules')).not.toBeNull();
    expect(page.element.querySelectorAll('.how').length).toBeGreaterThan(0);
  });

  it('shows the lines of the chosen panel, and remembers the choice', async () => {
    const steam = items.filter((i) => i.variants?.['steam'] !== null).map((i) => i.variants?.['steam']?.item ?? i.item);
    expect(steam).not.toEqual(items.map((i) => i.item));
    const page = await showPage(ChecklistsPage, { syllabus });
    await page.click('Steam gauges');
    expect(page.texts('.item .line > span:first-child')).toEqual(steam);
    expect(page.texts('.print-only')[0]).toContain('quick (Steam gauges)');
    expect(localStorage.getItem('positiverate.checklists.variant')).toBe('steam');
    const again = await showPage(ChecklistsPage, { syllabus, stored: { 'checklists.variant': 'steam' } });
    expect(again.texts('.item .line > span:first-child')).toEqual(steam);
  });

  it('offers no variant where the course names none', async () => {
    const page = await showPage(ChecklistsPage, { syllabus: { ...syllabus, checklists: { ...syllabus.checklists!, variants: undefined } } });
    expect(page.element.querySelector('[aria-label="Aircraft variant"]')).toBeNull();
    expect(page.texts('.item .line > span:first-child')).toEqual(items.map((i) => i.item));
  });

  it('marks a line as checked on a click, each checklist keeping its own marks', async () => {
    localStorage.removeItem('checklists.marks.v1');
    const page = await showPage(ChecklistsPage, { syllabus });
    expect(page.element.querySelector('.tally')).toBeNull();
    page.element.querySelector<HTMLButtonElement>('.item')!.click();
    await page.fixture.whenStable();
    expect(page.element.querySelectorAll('.item.done')).toHaveLength(1);
    await page.click('Full');
    expect(page.element.querySelectorAll('.item.done')).toHaveLength(0);
    await page.click('Quick');
    await page.click('Clear all');
    expect(page.element.querySelectorAll('.item.done')).toHaveLength(0);
  });

  it('prints on A4', async () => {
    const print = vi.spyOn(window, 'print').mockImplementation(() => undefined);
    const page = await showPage(ChecklistsPage, { syllabus });
    await page.click('Print or save as PDF');
    expect(document.getElementById('print-page-size')?.textContent).toContain('size: A4 portrait');
    expect(print).toHaveBeenCalledOnce();
    print.mockRestore();
  });

  it('says so when the course has no checklists', async () => {
    const page = await showPage(ChecklistsPage, { syllabus: madeUpCourse([1]) });
    expect(page.text()).toContain('this course has no checklists');
  });
});
