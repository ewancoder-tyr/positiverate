import { describe, expect, it } from 'vitest';
import { Logbook } from '../api.service';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { ADVANCED } from '../testing/syllabus-files.spec-helper';
import { HomePage } from './home.page';

const syllabus = realSyllabus();
const main = syllabus.lessons;

const BOOK: Logbook = {
  requirements: [],
  perCourse: [],
  entries: [
    { id: 'a1', courseId: 'positive-rate-ppl', exerciseId: main[0].id, lesson: main[0].title, passed: true, flightId: 'f1', flightSeconds: 3600, aircraft: 'Cessna 172', startWallMs: 2000, seconds: 3600, airborneSeconds: 3000, landings: 2, pausedSeconds: 0, acceleratedSeconds: 0, endedInAir: false, hidden: false },
    { id: 'a2', courseId: 'positive-rate-ppl', exerciseId: main[1].id, lesson: main[1].title, passed: false, flightId: 'f2', flightSeconds: 600, aircraft: 'Cessna 172', startWallMs: 1000, seconds: 600, airborneSeconds: 600, landings: 0, pausedSeconds: 0, acceleratedSeconds: 0, endedInAir: true, hidden: true },
  ],
  totals: { seconds: 3660, airborneSeconds: 3000, landings: 2, flights: 1, airports: 1, perAircraft: [], perCourse: [] },
};

describe('HomePage', () => {
  it('welcomes a new student with the tour and the first lesson', async () => {
    const page = await showPage(HomePage, { syllabus });
    expect(page.text()).toContain('New here? How it works');
    expect(page.texts('.next')[0]).toContain('Start');
    expect(page.texts('.next-title')[0]).toContain(main[0].title);
  });

  it('marks an unfinished course by its name and says once what the mark means; a finished course has neither', async () => {
    const finished = await showPage(HomePage, { syllabus });
    expect(finished.element.querySelector('app-wip-mark')).toBeNull();
    expect(finished.text()).not.toContain('unfinished');

    const unfinished = await showPage(HomePage, { syllabus: realSyllabus(ADVANCED) });
    expect(unfinished.element.querySelector('.eyebrow app-wip-mark')?.textContent).toBe('WIP');
    expect(unfinished.texts('.wip-note')).toEqual(['WIPThis course is unfinished: it has not been reviewed or tested.']);
  });

  it('hides the tour for good once dismissed, and brings it back on request', async () => {
    const page = await showPage(HomePage, { syllabus });
    await page.click('Got it, hide this');
    expect(page.element.querySelector('.tour')).toBeNull();
    expect(page.student().preferences.welcomed).toBe(true);
    await page.click('How it works');
    expect(page.texts('.tour h2')).toEqual(['How it works']);
  });

  it('continues from the first lesson not done, and does not link the locked ones after it', async () => {
    const page = await showPage(HomePage, { syllabus, done: [main[0].id], preferences: { welcomed: true } });
    expect(page.texts('.next')[0]).toContain('Continue');
    expect(page.texts('.next-title')[0]).toContain(main[1].title);
    expect(page.texts('.log li.locked .log-title')).toEqual(main.slice(2, 5).map((l) => l.title));
    expect(page.element.querySelectorAll('.log li.locked a')).toHaveLength(0);
  });

  it('links the lessons after the next one when locking is off', async () => {
    const page = await showPage(HomePage, { syllabus, preferences: { lockLessons: false } });
    expect(page.element.querySelectorAll('.log li a')).toHaveLength(3);
  });

  it('shows the logbook totals and the latest debriefs, leaving out flights that do not count', async () => {
    const page = await showPage(HomePage, { syllabus, api: { logbook: () => Promise.resolve(BOOK) } });
    expect(page.texts('.stats b')).toEqual(['1:01', '1', '2', `0/${main.length}`]);
    expect(page.texts('.recent li')).toHaveLength(1);
    expect(page.texts('.recent li')[0]).toContain(main[0].title);
    expect(page.element.querySelector('.recent a')?.getAttribute('href')).toBe('/attempts/a1');
  });

  it('says so when the server is down', async () => {
    const page = await showPage(HomePage, { syllabus });
    expect(page.text()).toContain('The server isn’t running');
    expect(page.texts('.stats b').slice(0, 3)).toEqual(['–', '–', '–']);
  });

  it('points back to the exercise being recorded', async () => {
    const page = await showPage(HomePage, { syllabus });
    expect(page.element.querySelector('.flying')).toBeNull();
    page.live.state.set({ connected: true, attempt: { id: 'a1', courseId: 'positive-rate-ppl', exerciseId: main[3].id, elapsedS: 5, tryNumber: 1, done: false, autoEnd: false, partId: 'main', parts: [] } });
    await page.settle();
    expect(page.texts('.flying')[0]).toContain(main[3].title);
    expect(page.element.querySelector('.flying')?.getAttribute('href')).toBe(`/exercises/${main[3].id}`);
  });

  it('shows each stage with its count, and which one is current', async () => {
    const stageOne = main.filter((l) => l.stage === 1);
    const page = await showPage(HomePage, { syllabus, done: stageOne.map((l) => l.id) });
    const stages = [...page.element.querySelectorAll('.route li')];
    expect(stages).toHaveLength(syllabus.course.stages.length);
    expect(stages[0].classList.contains('complete')).toBe(true);
    expect(stages[1].classList.contains('current')).toBe(true);
    expect(stages[0].textContent).toContain(`${stageOne.length}/${stageOne.length}`);
  });

  it('sends a student who has finished the course on to more courses, with the flight plan at hand', async () => {
    const page = await showPage(HomePage, { syllabus, done: main.map((l) => l.id) });
    expect(page.text()).toContain(`All ${main.length} lessons done.`);
    expect(page.element.querySelector('.next-go')?.getAttribute('href')).toBe('/courses');
    expect(page.element.querySelector('.next a.inline')?.getAttribute('href')).toBe('/plan');
  });

  it('always shows the way to the course catalog, a new student included', async () => {
    const page = await showPage(HomePage, { syllabus });
    const card = page.element.querySelector('.other-courses .catalog')!;
    expect(card.textContent).toContain('Course catalog');
    expect(card.getAttribute('href')).toBe('/courses');
  });
});
