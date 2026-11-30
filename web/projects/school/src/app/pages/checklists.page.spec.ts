import { describe, expect, it, vi } from 'vitest';
import { madeUpCourse } from '../testing/syllabus-files.spec-helper';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { ChecklistsPage } from './checklists.page';

const syllabus = realSyllabus();
const [quick, full] = syllabus.checklists!.sets;
const CHECKLISTS = quick.sections;
const FULL_CHECKLISTS = full.sections;
const titles = (sections: { lists: { title: string }[] }[]) => sections.flatMap((s) => s.lists.map((l) => l.title));

describe('ChecklistsPage', () => {
  it('opens on the quick checklists', async () => {
    const page = await showPage(ChecklistsPage, { syllabus });
    expect(page.texts('.check-section h2')).toEqual(CHECKLISTS.map((s) => s.title));
    expect(page.texts('.check-list h3')).toEqual(titles(CHECKLISTS));
    expect(page.element.querySelector('.check-rules')).toBeNull();
  });

  it('switches to the full checklists, with the rules and how each item is done', async () => {
    const page = await showPage(ChecklistsPage, { syllabus });
    await page.click('Full');
    expect(page.texts('.check-list h3')).toEqual(titles(FULL_CHECKLISTS));
    expect(page.element.querySelector('.sheet')?.classList.contains('full')).toBe(true);
    expect(page.element.querySelector('.check-rules')).not.toBeNull();
    expect(page.element.querySelectorAll('.how').length).toBeGreaterThan(0);
  });

  it('shows both panels where steam and G1000 differ', async () => {
    const differing = CHECKLISTS.flatMap((s) => s.lists.flatMap((l) => l.items)).filter((i) => i.steam !== undefined || i.steamItem !== undefined);
    const page = await showPage(ChecklistsPage, { syllabus });
    expect(page.element.querySelectorAll('.two.steam')).toHaveLength(differing.length);
    expect(page.texts('.two:not(.steam) .tag')).toEqual(differing.map(() => 'G1000'));
  });

  it('marks a line as checked on a click, each view keeping its own marks', async () => {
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
