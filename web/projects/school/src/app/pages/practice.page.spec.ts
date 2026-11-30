import { describe, expect, it } from 'vitest';
import { SkillStanding } from '../api/contracts';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { HomePage } from './home.page';
import { PracticePage } from './practice.page';

const syllabus = realSyllabus();

const drillsOf = (lessons: string[]) =>
  syllabus.exercises.filter((e) => lessons.includes(e.exerciseId)).flatMap((e) => e.parts!.map((p) => ({ exerciseId: e.exerciseId, partId: p.id, tries: 0, history: [] })));

/** One drill flown twice, 76.1 and then 82.4: a tenth of the way to a full score. */
const STANDING: SkillStanding[] = [
  {
    skillId: 'feet',
    score: 8.2,
    form: 7.9,
    drills: drillsOf(['taxi-patterns', 'braking', 'rudder-air']).map((d) =>
      d.partId === 'gentle'
        ? { ...d, best: 82.4, bestAt: '2026-11-15T10:00:00Z', tries: 2, latest: 82.4, form: 79.3, history: [{ score: 76.1, at: '2026-11-15T09:58:00Z' }, { score: 82.4, at: '2026-11-15T10:00:00Z' }] }
        : d,
    ),
  },
  { skillId: 'yoke', score: 0, form: 0, drills: drillsOf(['attitude-stops']) },
  { skillId: 'energy', score: 0, form: 0, drills: drillsOf(['speed-changes', 'level-offs']) },
];

describe('PracticePage', () => {
  it('lists each skill with its lessons and every drill, flown or not', async () => {
    const page = await showPage(PracticePage, { syllabus, api: { practice: () => Promise.resolve(STANDING) } });
    expect(page.texts('.skill .name')).toEqual(['Rudder pedals and brakes', 'Bank and pitch by hand', 'Pitch, power, and trim']);
    expect(page.texts('.skill .score')[0]).toBe('8/100 · form 8');
    expect(page.texts('.lesson h2')).toEqual(['Taxi patterns', 'Braking straight', 'Rudder in the air', 'Stopping where you mean to', 'Changing airspeed without changing altitude', 'Leveling off on an altitude']);
    expect(page.texts('.drills li')).toHaveLength(19);
    expect(page.texts('.drills li').filter((t) => t.includes('Not done yet'))).toHaveLength(18);
    const gentle = page.element.querySelectorAll('.drills li')[[...page.texts('.drills li')].findIndex((t) => t.includes('A gentle, even stop'))];
    expect(gentle.textContent).toContain('2 tries');
    expect(gentle.querySelector('.latest')?.textContent).toBe('82');
    expect(gentle.querySelector('.form')?.textContent).toBe('79');
    expect(gentle.querySelector('.best')?.textContent).toBe('82');
    expect(gentle.querySelectorAll('app-drill-trend circle')).toHaveLength(2);
    expect(page.text()).toContain('1 of 10 drills done');
    expect([...page.element.querySelectorAll('.lesson a.primary')].map((a) => a.getAttribute('href'))).toEqual(
      ['taxi-patterns', 'braking', 'rudder-air', 'attitude-stops', 'speed-changes', 'level-offs'].map((id) => `/exercises/${id}`),
    );
  });

  it('still lists the drills when the server is down, and says the scores are missing', async () => {
    const page = await showPage(PracticePage, { syllabus });
    expect(page.text()).toContain('your scores can’t be read');
    expect(page.texts('.drills li')).toHaveLength(19);
  });

  it('keeps practice out of the course: its lessons are never locked and are in no stage', async () => {
    const practice = syllabus.practice!;
    expect(practice.map((l) => l.id)).toEqual(['taxi-patterns', 'braking', 'rudder-air', 'attitude-stops', 'speed-changes', 'level-offs']);
    expect(syllabus.lessons.some((l) => practice.some((p) => p.id === l.id))).toBe(false);
  });
});

describe('HomePage, precision practice', () => {
  it('shows each skill’s score as a number to beat, linked to the practice page', async () => {
    const page = await showPage(HomePage, { syllabus, api: { practice: () => Promise.resolve(STANDING) } });
    expect(page.texts('.skills .name')).toEqual(['Rudder pedals and brakes', 'Bank and pitch by hand', 'Pitch, power, and trim']);
    expect(page.texts('.skills .score')).toEqual(['8/100 · form 8', '0/100 · form 0', '0/100 · form 0']);
    expect(page.element.querySelector('.skills a')?.getAttribute('href')).toBe('/practice');
  });
});
