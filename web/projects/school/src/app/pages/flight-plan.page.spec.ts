import { describe, expect, it } from 'vitest';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { FlightPlanPage } from './flight-plan.page';

const syllabus = realSyllabus();
const main = syllabus.lessons;
const inStage = (n: number) => main.filter((l) => l.stage === n);

describe('FlightPlanPage', () => {
  it('lists every stage with its sections and how many lessons are done', async () => {
    const page = await showPage(FlightPlanPage, { syllabus, done: [main[0].id] });
    const stages = [...page.element.querySelectorAll('.stage-list li')];
    expect(stages).toHaveLength(syllabus.course.stages.length);
    expect(stages[0].textContent).toContain(syllabus.course.stages[0].title);
    expect(stages[0].textContent).toContain(`1/${inStage(1).length}`);
    expect(stages[0].querySelectorAll('.stage-sections > span')).toHaveLength(syllabus.course.stages[0].sections.length);
    expect(stages[0].querySelector('a')?.getAttribute('href')).toBe('/plan/1');
  });

  it('marks finished stages and the current one', async () => {
    const page = await showPage(FlightPlanPage, { syllabus, done: inStage(1).map((l) => l.id) });
    const stages = [...page.element.querySelectorAll('.stage-list li')];
    expect(stages[0].classList.contains('complete')).toBe(true);
    expect(stages[0].textContent).toContain('✓ Complete');
    expect(stages[1].classList.contains('current')).toBe(true);
    expect(stages[2].classList.contains('current')).toBe(false);
  });

  it('offers the next lesson, or says the course is done', async () => {
    const page = await showPage(FlightPlanPage, { syllabus });
    expect(page.element.querySelector('a.next')?.getAttribute('href')).toBe(`/exercises/${main[0].id}`);
    const finished = await showPage(FlightPlanPage, { syllabus, done: main.map((l) => l.id) });
    expect(finished.element.querySelector('a.next')).toBeNull();
    expect(finished.texts('.next')[0]).toContain(`All ${main.length} lessons logged.`);
  });
});
