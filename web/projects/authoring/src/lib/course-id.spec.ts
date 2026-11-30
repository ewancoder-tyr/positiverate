import { idFromTitle, isCourseId } from './course-id';

describe('a course id', () => {
  it('is made from a title', () => {
    expect(idFromTitle('My Course, 2nd!')).toBe('my-course-2nd');
    expect(idFromTitle('  C172 PPL: First Solo ')).toBe('c172-ppl-first-solo');
    expect(idFromTitle('???')).toBe('');
    expect(isCourseId(idFromTitle('x'.repeat(80) + ' y'))).toBe(true);
  });

  it('is lower-case letters, digits, and hyphens', () => {
    expect(isCourseId('my-course-2')).toBe(true);
    expect(isCourseId('My-course')).toBe(false);
    expect(isCourseId('my--course')).toBe(false);
    expect(isCourseId('../x')).toBe(false);
    expect(isCourseId('')).toBe(false);
  });
});
