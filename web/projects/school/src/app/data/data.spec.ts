import { describe, expect, it } from 'vitest';
import { OUR_COURSES, checklistsFile, courseFile, lessonFiles, theoryFile } from '../testing/syllabus-files.spec-helper';

// The server checks the lessons and the course against each other when it starts.
// These tests cover what the school asks of its own courses beyond that: theory topics, further reading, and checklists.
describe.each(OUR_COURSES)('lessons and the web app, in %s', (course) => {
  const THEORY = theoryFile(course);
  const theory = new Set<string>(THEORY.map((t) => t.id));
  const [quick, full] = checklistsFile(course).sets;

  it('only names theory topics the course has', () => {
    for (const lesson of lessonFiles(course)) {
      lesson.theory.forEach((t) => expect(theory.has(t), `${lesson.id} ${t}`).toBe(true));
    }
    for (const section of courseFile(course).stages.flatMap((s) => s.sections)) {
      section.theory.forEach((t) => expect(theory.has(t), `${section.id} ${t}`).toBe(true));
    }
  });

  it('gives every lesson further reading from the FAA or the regulations', () => {
    // A milestone teaches nothing new: it looks back over its stage.
    for (const lesson of lessonFiles(course).filter((l) => l.kind !== 'milestone')) {
      expect(lesson.context.readMore.some((r) => r.url.includes('faa.gov') || r.url.includes('ecfr.gov')), lesson.id).toBe(true);
    }
  });

  it('explains every checklist', () => {
    for (const list of quick.sections.flatMap((s) => s.lists)) expect(list.why, list.title).toBeTruthy();
  });

  // A course can do with one set of checklists: C172 PPL: Extreme conditions has only the procedures it flies.
  it.skipIf(!full)('fills in the full checklist', () => {
    const lists = full.sections.flatMap((s) => s.lists);
    expect(new Set(lists.map((l) => l.title)).size).toBe(lists.length);
    for (const l of lists) {
      expect(l.items.length, l.title).toBeGreaterThan(0);
      l.items.forEach((row) => expect(row.action, `${l.title} ${row.item}`).toBeTruthy());
    }
  });

  it('keeps the core theory topics first and fills in the background topics', () => {
    const firstAdditional = THEORY.findIndex((t) => t.additional);
    expect(firstAdditional).toBeGreaterThan(0);
    expect(THEORY.slice(firstAdditional).every((t) => t.additional)).toBe(true);
    expect(new Set(THEORY.map((t) => t.id)).size).toBe(THEORY.length);
    for (const t of THEORY) {
      if (t.additional) expect(t.sections?.length, t.id).toBeGreaterThan(0);
      else expect(t.points.length, t.id).toBeGreaterThan(0);
    }
  });
});
