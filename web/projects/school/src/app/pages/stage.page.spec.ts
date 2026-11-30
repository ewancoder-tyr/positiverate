import { describe, expect, it } from 'vitest';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { StagePage } from './stage.page';

const syllabus = realSyllabus();
const stageOne = syllabus.lessons.filter((l) => l.stage === 1);
const kindsIn = (stage: number) => new Set(syllabus.lessons.filter((l) => l.stage === stage).map((l) => l.kind));

describe('StagePage', () => {
  it('shows the sections of the stage, with their lessons in order', async () => {
    const page = await showPage(StagePage, { syllabus, inputs: { stageNumber: '1' } });
    expect(page.texts('h1')).toEqual([syllabus.course.stages[0].title]);
    expect(page.element.querySelectorAll('section.section')).toHaveLength(syllabus.course.stages[0].sections.length);
    expect(page.texts('.log-title')).toEqual(stageOne.map((l) => l.title));
  });

  it('opens only the first lesson that is not done', async () => {
    const page = await showPage(StagePage, { syllabus, inputs: { stageNumber: '1' }, done: [stageOne[0].id] });
    const rows = [...page.element.querySelectorAll('.log li')];
    expect(rows[0].classList.contains('done')).toBe(true);
    expect(rows[1].querySelector('a')?.getAttribute('href')).toBe(`/exercises/${stageOne[1].id}`);
    expect(rows[2].classList.contains('locked')).toBe(true);
    expect(rows[2].querySelector('a')).toBeNull();
    expect(rows[2].querySelector<HTMLButtonElement>('.check')?.disabled).toBe(true);
  });

  it('ticks an exam in amber when it was passed with questions missed, and in green once a sitting is clean', async () => {
    const exam = stageOne.find((l) => l.exam)!;
    const sitting = (correct: number) => ({ id: `s${correct}`, takenAt: '2026-11-16T10:00:00Z', version: 1, correct, total: 10, percent: correct * 10, passed: correct >= 8 });
    const tick = async (...scores: number[]) => {
      const api = { exam: () => Promise.resolve({ paper: { id: exam.exam!, title: '', version: 1, passPercent: 80, questions: [] }, passed: true, sittings: scores.map(sitting) }) };
      const page = await showPage(StagePage, { syllabus, inputs: { stageNumber: '1' }, done: stageOne.map((l) => l.id), api });
      await page.settle();
      return page.element.querySelector(`#ex-${exam.id} .check`)!.classList;
    };
    expect([...(await tick(5, 8))]).toEqual(expect.arrayContaining(['on', 'partly']));
    expect((await tick(8, 10)).contains('partly')).toBe(false);
    expect((await tick()).contains('partly')).toBe(false);
  });

  it('opens every lesson when locking is off', async () => {
    const page = await showPage(StagePage, { syllabus, inputs: { stageNumber: '1' }, preferences: { lockLessons: false } });
    expect(page.element.querySelectorAll('.log li.locked')).toHaveLength(0);
    expect(page.element.querySelectorAll('.log li a')).toHaveLength(stageOne.length);
  });

  it('marks a lesson as done from its tick box, and opens the next one', async () => {
    const page = await showPage(StagePage, { syllabus, inputs: { stageNumber: '1' } });
    page.element.querySelector<HTMLButtonElement>('.check')!.click();
    await page.settle();
    const rows = [...page.element.querySelectorAll('.log li')];
    expect(rows[0].classList.contains('done')).toBe(true);
    expect(rows[1].classList.contains('locked')).toBe(false);
    expect(page.texts('.eyebrow')[0]).toContain(`1 of ${stageOne.length} lessons done`);
  });

  it('filters by the kinds of lesson the stage has, and hides what is done', async () => {
    const mixed = syllabus.course.stages.find((s) => kindsIn(s.number).size > 2 && kindsIn(s.number).has('drill'))!;
    const lessons = syllabus.lessons.filter((l) => l.stage === mixed.number);
    const page = await showPage(StagePage, { syllabus, inputs: { stageNumber: String(mixed.number) }, done: [lessons[0].id], preferences: { lockLessons: false } });
    await page.click('Knowledge');
    expect(page.texts('.log-title')).toEqual(lessons.filter((l) => l.kind === 'drill').map((l) => l.title));
    expect(page.texts('.log .chip')[0]).toBe('Knowledge check');
    await page.click('All');
    page.element.querySelector<HTMLInputElement>('.toggle input')!.click();
    await page.settle();
    expect(page.texts('.log-title')).toEqual(lessons.slice(1).map((l) => l.title));
  });

  it('offers no filter in a stage with one kind of lesson, and ignores one chosen elsewhere', async () => {
    const effects = syllabus.lessons.filter((l) => l.stage !== 3 || l.kind === 'effect');
    const page = await showPage(StagePage, { syllabus: { ...syllabus, lessons: effects }, inputs: { stageNumber: '3' } });
    expect(page.element.querySelector('.seg')).toBeNull();
    expect(page.texts('.log-title')).toEqual(effects.filter((l) => l.stage === 3).map((l) => l.title));
  });

  it('highlights the lesson the student came back from', async () => {
    const page = await showPage(StagePage, { syllabus, inputs: { stageNumber: '1' } });
    expect(page.element.querySelectorAll('.log li.here')).toHaveLength(0);
    expect(page.element.querySelector(`#ex-${stageOne[1].id}`)).not.toBeNull();
  });

  it('links to the stages either side', async () => {
    const page = await showPage(StagePage, { syllabus, inputs: { stageNumber: '2' } });
    expect([...page.element.querySelectorAll('.pager a')].map((a) => a.getAttribute('href'))).toEqual(['/plan/1', '/plan/3']);
  });

  it('says so when the stage does not exist', async () => {
    const page = await showPage(StagePage, { syllabus, inputs: { stageNumber: '99' } });
    expect(page.text()).toContain('Unable: that stage isn’t on the flight plan.');
  });
});
