import { describe, expect, it } from 'vitest';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { WelcomePage } from './welcome.page';

const syllabus = realSyllabus();
const main = syllabus.lessons;

describe('WelcomePage', () => {
  it('sends a new student to the flight plan', async () => {
    const page = await showPage(WelcomePage, { syllabus });
    const start = page.element.querySelector('.welcome-cta a')!;
    expect(start.textContent).toContain('See the flight plan');
    expect(start.getAttribute('href')).toBe('/plan');
  });

  it('says where more courses are', async () => {
    const page = await showPage(WelcomePage, { syllabus });
    const section = [...page.element.querySelectorAll('section')].find((s) => s.querySelector('h2')?.textContent === 'More courses')!;
    expect(section.querySelector('a')?.getAttribute('href')).toBe('/courses');
  });

  it('sends a returning student straight to the next lesson', async () => {
    const page = await showPage(WelcomePage, { syllabus, done: [main[0].id] });
    const start = page.element.querySelector('.welcome-cta a')!;
    expect(start.textContent).toContain(`Continue: ${main[1].title}`);
    expect(start.getAttribute('href')).toBe(`/exercises/${main[1].id}`);
  });

  it('lays out the career path: each stage with its progress, then what comes after', async () => {
    const stageOne = main.filter((l) => l.stage === 1);
    const page = await showPage(WelcomePage, { syllabus, done: stageOne.map((l) => l.id) });
    const legs = [...page.element.querySelectorAll('.career li')];
    expect(legs).toHaveLength(syllabus.course.stages.length + 2);
    expect(legs[0].classList.contains('complete')).toBe(true);
    expect(legs[0].textContent).toContain(`${stageOne.length}/${stageOne.length}`);
    expect(legs[1].classList.contains('current')).toBe(true);
    expect(legs.filter((l) => l.classList.contains('later'))).toHaveLength(2);
  });
});
