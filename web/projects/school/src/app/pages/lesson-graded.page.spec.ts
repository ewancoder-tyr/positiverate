import { describe, expect, it } from 'vitest';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { LessonGradedPage } from './lesson-graded.page';

const syllabus = realSyllabus();

describe('LessonGradedPage', () => {
  it('lists the standards and every step with its targets, and leads back to the lesson', async () => {
    const lesson = syllabus.lessons.find((l) => l.id === 'straight-level')!;
    const page = await showPage(LessonGradedPage, { syllabus, inputs: { id: lesson.id }, api: { attempts: () => Promise.resolve([]) } });
    expect(page.texts('h1')).toEqual(['What is graded']);
    expect(page.texts('.ex-main > section > h2')).toContain('Standards');
    expect(page.texts('.graded h2')).toEqual(['Steps and targets']);
    expect(page.element.querySelectorAll('.graded-list li').length).toBeGreaterThan(0);
    expect(page.element.querySelector('.lesson-tabs a')?.getAttribute('href')).toBe(`/exercises/${lesson.id}`);
    expect(page.texts('.crumbs span').join(' ')).toContain(lesson.title);
  });

  it('draws the traffic pattern where the lesson asks for it', async () => {
    const lesson = syllabus.lessons.find((l) => l.diagram === 'pattern')!;
    const page = await showPage(LessonGradedPage, { syllabus, inputs: { id: lesson.id }, api: { attempts: () => Promise.resolve([]) } });
    expect(page.element.querySelector('.block-annotated-image svg')).not.toBeNull();
    expect(page.texts('.point-title')).toContain('On final');
  });

  it('says so when the exercise does not exist', async () => {
    const page = await showPage(LessonGradedPage, { syllabus, inputs: { id: 'nope' } });
    expect(page.text()).toContain('Unable: no such lesson on the flight plan.');
  });
});
