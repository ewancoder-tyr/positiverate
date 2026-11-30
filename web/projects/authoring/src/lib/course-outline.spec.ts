import { addSection, addStage, kindOf, lessonsOf, moveLesson, moveSection, moveStage, placeLesson, removeSection, removeStage, sectionsOf, setStage, stagesOf, unplaced } from './course-outline';
import { Json } from './shape-values';

const course: Json = {
  intro: 'kept',
  stages: [
    { number: 1, title: 'One', summary: '', sections: [{ id: 'a', title: 'A', summary: '', lessons: ['l1', 'l2'] }, { id: 'b', title: 'B', summary: '', lessons: [] }] },
    { number: 2, title: 'Two', summary: '', sections: [{ id: 'c', title: 'C', summary: '', lessons: ['l3'] }] },
  ],
};

/** The course as "stage title: section id (lessons)". */
function shape(value: Json): string[] {
  return stagesOf(value).map((s) => `${s['number']} ${s['title']}: ${sectionsOf(s).map((x) => `${x['id']}(${lessonsOf(x).join(',')})`).join(' ')}`);
}

describe('the outline of a course', () => {
  it('adds a stage with a section, numbered after the others, and keeps the rest of the file', () => {
    const added = addStage(course);
    expect(shape(added)).toEqual(['1 One: a(l1,l2) b()', '2 Two: c(l3)', '3 New stage: section-4()']);
    expect(added['intro']).toBe('kept');
    expect(shape(addSection(course, 1))[1]).toBe('2 Two: c(l3) section-4()');
  });

  it('moves a stage and numbers the stages again', () => {
    expect(shape(moveStage(course, 1, -1))).toEqual(['1 Two: c(l3)', '2 One: a(l1,l2) b()']);
    expect(shape(moveStage(course, 0, -1))).toEqual(shape(course));
  });

  it('moves a section within its stage and across to the next', () => {
    expect(shape(moveSection(course, 0, 0, 1))[0]).toBe('1 One: b() a(l1,l2)');
    expect(shape(moveSection(course, 0, 1, 1))).toEqual(['1 One: a(l1,l2)', '2 Two: b() c(l3)']);
    expect(shape(moveSection(course, 1, 0, -1))).toEqual(['1 One: a(l1,l2) b() c(l3)', '2 Two: ']);
  });

  it('moves a lesson within its section and across sections and stages', () => {
    expect(shape(moveLesson(course, { stage: 0, section: 0, lesson: 0 }, 1))[0]).toBe('1 One: a(l2,l1) b()');
    expect(shape(moveLesson(course, { stage: 0, section: 0, lesson: 1 }, 1))[0]).toBe('1 One: a(l1) b(l2)');
    expect(shape(moveLesson(course, { stage: 1, section: 0, lesson: 0 }, -1))).toEqual(['1 One: a(l1,l2) b(l3)', '2 Two: c()']);
    expect(shape(moveLesson(course, { stage: 0, section: 0, lesson: 0 }, -1))).toEqual(shape(course));
  });

  it('changes a title, removes, places, and finds the lessons in no section', () => {
    expect(shape(setStage(course, 0, { title: 'First' }))[0]).toBe('1 First: a(l1,l2) b()');
    expect(shape(removeStage(course, 0))).toEqual(['1 Two: c(l3)']);
    expect(shape(removeSection(course, 0, 0))[0]).toBe('1 One: b()');
    expect(shape(placeLesson(course, 0, 1, 'l9'))[0]).toBe('1 One: a(l1,l2) b(l9)');
    const lessons = ['l1', 'l2', 'l3', 'l4'].map((id) => ({ id, title: id, kind: 'ground', flown: false }));
    expect(unplaced(course, lessons).map((l) => l.id)).toEqual(['l4']);
  });

  it('names what a lesson is', () => {
    expect(kindOf({ kind: 'maneuver', flown: true }).word).toBe('Flown');
    expect(kindOf({ kind: 'drill', flown: false }).word).toBe('Questions');
    expect(kindOf(undefined).tone).toBe('missing');
  });
});
