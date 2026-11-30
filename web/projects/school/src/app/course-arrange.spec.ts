import { arrange, matches } from './course-arrange';

const course = (title: string, updatedAt?: string, addedAt?: string) => ({ title, updatedAt, addedAt });

describe('arrange', () => {
  const courses = [
    course('First Solo', '2026-11-20T00:00:00Z', '2026-11-01T00:00:00Z'),
    course('Made here'),
    course('Advanced', '2026-11-23T00:00:00Z', '2026-11-02T00:00:00Z'),
  ];
  const titles = (list: { title: string }[]) => list.map((c) => c.title);

  it('finds a course by every word of its name, in any case and order', () => {
    expect(matches('C172 PPL: Extreme conditions', 'extreme c172')).toBe(true);
    expect(matches('C172 PPL: Extreme conditions', 'extreme night')).toBe(false);
    expect(matches('Anything', '  ')).toBe(true);
  });

  it('keeps the order given, or sorts by name, or by a date with the latest first and a course without one last', () => {
    expect(titles(arrange(courses, '', 'default', (c) => c))).toEqual(['First Solo', 'Made here', 'Advanced']);
    expect(titles(arrange(courses, '', 'name', (c) => c))).toEqual(['Advanced', 'First Solo', 'Made here']);
    expect(titles(arrange(courses, '', 'updated', (c) => c))).toEqual(['Advanced', 'First Solo', 'Made here']);
    expect(titles(arrange(courses, '', 'added', (c) => c))).toEqual(['Advanced', 'First Solo', 'Made here']);
    expect(titles(arrange(courses, 'solo', 'name', (c) => c))).toEqual(['First Solo']);
    // The list given is left as it was.
    expect(titles(courses)).toEqual(['First Solo', 'Made here', 'Advanced']);
  });
});
