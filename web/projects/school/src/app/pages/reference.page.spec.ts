import { describe, expect, it } from 'vitest';
import { madeUpCourse } from '../testing/syllabus-files.spec-helper';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { ReferencePage } from './reference.page';

const syllabus = realSyllabus();
const blocks = syllabus.reference!.blocks;

describe('ReferencePage', () => {
  it('shows the aircraft figures of the course, each with its published value where the course differs', async () => {
    const figures = blocks.find((b) => b.type === 'figures')!.figures!;
    const page = await showPage(ReferencePage, { syllabus });
    expect(page.text()).toContain(syllabus.reference!.title);
    const rows = [...page.element.querySelectorAll('.block-figures tbody tr')];
    expect(rows.map((r) => r.querySelector('th')?.textContent)).toEqual(figures.map((n) => n.label));
    expect(page.texts('.source')).toEqual(figures.filter((n) => n.source).map((n) => n.source));
    // A figure's value is written with the course's variable, and shown with its number.
    expect(figures.find((f) => f.id === 'vy')?.value).toBe('75 kts');
  });

  it('draws the airspeed arcs in order along the tape, with the red line at never-exceed', async () => {
    const tape = { min: 30, max: 175, neverExceed: 163, arcs: [{ label: 'Flaps range', from: 40, to: 85, tone: 'white' }, { label: 'Normal range', from: 48, to: 128, tone: 'green' }], marks: [{ label: 'Vy', knots: 75 }] };
    const page = await showPage(ReferencePage, { syllabus: { ...madeUpCourse([1]), reference: { title: 'Reference', blocks: [{ type: 'speed-tape', title: 'Airspeed indicator', tape }] } } });
    const bands = [...page.element.querySelectorAll<HTMLElement>('.band')];
    expect(bands.map((b) => b.className)).toEqual(['band white', 'band green']);
    const left = (e: HTMLElement) => parseFloat(e.style.left);
    expect(left(page.element.querySelector<HTMLElement>('.redline')!)).toBeGreaterThan(Math.max(...bands.map(left)));
    expect(page.texts('.legend li')).toHaveLength(2);
    expect(page.texts('.mark b')).toEqual(['Vy']);
  });

  it('draws a picture of the course with its labelled points, a table, and a text', async () => {
    const page = await showPage(ReferencePage, { syllabus: { ...madeUpCourse([1]), manifest: { id: 'made-up', format: 1, version: 1, title: 'Made up', summary: '', author: '', aircraft: 'C172' }, reference: { title: 'Reference', lede: 'About it.', blocks: [
      { type: 'annotated-image', title: 'Pattern', src: 'pattern.svg', alt: 'The pattern.', width: 960, height: 410, points: [{ x: 1, y: 2, labelX: 3, labelY: 4, title: 'On final', lines: ['Flaps 30', '70 kts'] }] },
      { type: 'table', title: 'Panels', columns: ['What', 'Steam'], rows: [['Airspeed', 'Top left']] },
      { type: 'text', title: 'Note', text: 'Read the POH.', items: ['One', 'Two'] },
    ] } } });
    expect(page.element.querySelector('.block-annotated-image image')?.getAttribute('href')).toBe('/api/courses/made-up/images/pattern.svg');
    expect(page.texts('.point-title')).toEqual(['On final']);
    expect(page.texts('.point-text')).toEqual(['Flaps 30', '70 kts']);
    expect(page.texts('.block-table tbody th')).toEqual(['Airspeed']);
    expect(page.texts('.block-text li')).toEqual(['One', 'Two']);
    expect(page.texts('h2')).toEqual(['Pattern', 'Panels', 'Note']);
  });

  it('says so when the course has no reference page', async () => {
    const page = await showPage(ReferencePage, { syllabus: madeUpCourse([1]) });
    expect(page.text()).toContain('this course has no reference page');
  });
});
