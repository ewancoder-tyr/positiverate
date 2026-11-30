import { describe, expect, it } from 'vitest';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { ExercisePage } from './exercise.page';
import { SHOW_LESSON_BACKGROUND } from '../features';

const syllabus = realSyllabus();
const main = syllabus.lessons;
/** Everything that is taught. A milestone has a page of its own kind, with its own tests. */
const taught = syllabus.lessons.filter((l) => l.kind !== 'milestone');
const open = { lockLessons: false };
const withTheory = { 'settings.lessonTheory': 'true' };

describe('ExercisePage', () => {
  it('shows every lesson of the syllabus focused: no theory part, no background, no notes', async () => {
    for (const lesson of taught) {
      const page = await showPage(ExercisePage, { syllabus, inputs: { id: lesson.id }, preferences: open });
      expect(page.texts('h1'), lesson.id).toEqual([lesson.title]);
      expect(page.texts('.lesson-part h2'), lesson.id).toEqual([]);
      expect(page.element.querySelector('details.topic, .inote, .task, app-where-to-look'), lesson.id).toBeNull();
      if (lesson.context) expect(page.text(), lesson.id).not.toContain(lesson.context.text);
      // A flown lesson is its briefing and the way to begin it: its short theory waits on the debrief. Any other lesson says what it asks for.
      if (syllabus.exercises.some((e) => e.exerciseId === lesson.id)) {
        expect(page.texts('.ex-head .briefing p'), lesson.id).toEqual([lesson.briefing]);
        expect(page.element.querySelector('.recorder .begin'), lesson.id).not.toBeNull();
        expect(page.element.querySelector('.lesson-theory, .graded, app-line-chart, .past'), lesson.id).toBeNull();
      } else {
        expect(page.text(), lesson.id).toContain(lesson.inBrief?.do ?? lesson.briefing);
      }
    }
  });

  it.skipIf(!SHOW_LESSON_BACKGROUND)('shows every lesson with its theory and its practice once theory is switched on', async () => {
    for (const lesson of taught) {
      const page = await showPage(ExercisePage, { syllabus, inputs: { id: lesson.id }, preferences: open, stored: withTheory });
      expect(page.texts('.lesson-part h2'), lesson.id).toEqual(['Theory', 'Practice']);
      expect(page.text(), lesson.id).toContain(lesson.briefing);
      if (lesson.context) expect(page.text(), lesson.id).toContain(lesson.context.text);
    }
  });

  it.skipIf(!SHOW_LESSON_BACKGROUND)('switches between focused and full on the page, and remembers it on this device', async () => {
    const lesson = main.find((l) => l.inBrief && l.instructorNotes?.length)!;
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: lesson.id }, preferences: open });
    expect(page.element.querySelector('.inote')).toBeNull();
    page.element.querySelector<HTMLInputElement>('.view-toggle input')!.click();
    await page.settle();
    expect(page.element.querySelector('.inote')).not.toBeNull();
    expect(localStorage.getItem('positiverate.settings.lessonTheory')).toBe('true');
  });

  it.skipIf(!SHOW_LESSON_BACKGROUND)('opens with the short theory of a main-course lesson, and keeps the wider topic folded', async () => {
    const lesson = main.find((l) => l.inBrief && l.theory.length)!;
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: lesson.id }, preferences: open, stored: withTheory });
    expect(page.texts('.lesson-theory dd')).toEqual([lesson.inBrief!.do, lesson.inBrief!.feel, lesson.inBrief!.why]);
    expect(page.element.querySelectorAll('details.topic[open]')).toHaveLength(0);
  });

  it('sends the student elsewhere to read and watch, then to the lessons here that build on it', async () => {
    const lesson = main.find((l) => l.kind === 'study')!;
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: lesson.id }, preferences: open });
    expect(page.texts('.study h2')).toEqual([lesson.study!.source]);
    expect([...page.element.querySelectorAll('.study-links a')].map((a) => a.getAttribute('href'))).toEqual(lesson.study!.links.map((l) => l.url));
    expect(page.element.querySelectorAll('.then a')).toHaveLength(lesson.study!.then.length);
    expect(page.element.querySelector('app-lesson-flight')).toBeNull();

    const flown = main.find((l) => l.kind === 'maneuver')!;
    expect((await showPage(ExercisePage, { syllabus, inputs: { id: flown.id }, preferences: open })).element.querySelector('.study')).toBeNull();
  });

  it('shows a flown lesson as one screen: its title, the way to begin, and links to what is optional', async () => {
    const lesson = main.find((l) => syllabus.exercises.some((e) => e.exerciseId === l.id))!;
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: lesson.id }, preferences: open });
    expect(page.texts('h1')).toEqual([lesson.title]);
    expect(page.texts('h2')).toEqual([]);
    expect([...page.element.querySelectorAll('.lesson-tabs a')].map((a) => a.getAttribute('href'))).toEqual([`/exercises/${lesson.id}`, `/exercises/${lesson.id}/graded`, `/exercises/${lesson.id}/recordings`]);
    await page.click('Mark as done');
    expect(page.student().done[lesson.id]).toBeDefined();
    // Once done there is nothing to undo by hand: a passed recording is what marks a flown lesson.
    expect(page.element.querySelector('.more')).toBeNull();
  });

  it('while the lesson is being recorded, shows the step being flown and nothing to read or to leave by', async () => {
    const lesson = main.find((l) => syllabus.exercises.some((e) => e.exerciseId === l.id))!;
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: lesson.id }, preferences: open, api: { attempts: () => Promise.resolve([]) } });
    page.live.state.set({ connected: true, flightId: 'f1', prompts: [], attempt: { id: 'a1', courseId: 'positive-rate-ppl', exerciseId: lesson.id, elapsedS: 3, tryNumber: 1, done: false, autoEnd: false, partId: 'main', parts: [] } });
    await page.settle();
    expect(page.element.querySelector('.say')).not.toBeNull();
    expect(page.element.querySelector('h1, .more, .lesson-tabs, .pager')).toBeNull();
  });

  it('shows questions with folded answers for a knowledge check, and no flight session', async () => {
    const lesson = main.find((l) => l.kind === 'drill')!;
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: lesson.id }, preferences: open });
    expect(page.texts('.drill summary')).toEqual(lesson.drill!.map((q) => q.q));
    expect(page.element.querySelector('.recorder')).toBeNull();
    expect(page.text()).toContain('Log it here when complete.');
  });

  it('stays shut until the lessons before it are done', async () => {
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: main[5].id } });
    expect(page.text()).toContain('This exercise opens when the earlier ones are done.');
    expect(page.text()).toContain(main[0].title);
    expect(page.element.querySelector('h1')).toBeNull();
  });

  it('marks the lesson as done, then offers the next one', async () => {
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: main[0].id } });
    expect(page.texts('.pager')[0]).toContain('Locked');
    await page.click('Mark as done');
    expect(page.texts('.board .primary')[0]).toBe('✓ Done');
    expect(page.element.querySelector('.next-ex')?.getAttribute('href')).toBe(`/exercises/${main[1].id}`);
    expect(page.texts('.pager')[0]).not.toContain('Locked');
    await page.click('✓ Done');
    expect(page.element.querySelector('.next-ex')).toBeNull();
  });

  it('leads back to its stage, with the lesson marked there', async () => {
    const inCourse = await showPage(ExercisePage, { syllabus, inputs: { id: main[0].id } });
    expect([...inCourse.element.querySelectorAll('.crumbs a')].map((a) => a.getAttribute('href'))).toEqual(['/plan', `/plan/1#ex-${main[0].id}`]);
  });

  it('says so when the exercise does not exist', async () => {
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: 'nope' } });
    expect(page.text()).toContain('Unable: no such lesson on the flight plan.');
  });
});
