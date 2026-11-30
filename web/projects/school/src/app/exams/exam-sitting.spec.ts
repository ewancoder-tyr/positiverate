import { describe, expect, it } from 'vitest';
import { ExamPaper, neededToPass } from './exam';
import { answersOf, beginSitting, choose, isAnswered, shuffled } from './exam-sitting';

const PAPER: ExamPaper = {
  id: 'test', title: 'Test', version: 4, passPercent: 80,
  questions: [
    { id: 'one', text: 'One?', multiple: false, options: [{ id: 'a', text: 'A' }, { id: 'b', text: 'B' }, { id: 'c', text: 'C' }] },
    { id: 'several', text: 'Several?', multiple: true, options: [{ id: 'a', text: 'A' }, { id: 'b', text: 'B' }] },
    { id: 'last', text: 'Last?', multiple: false, options: [{ id: 'a', text: 'A' }, { id: 'b', text: 'B' }] },
  ],
};

describe('a sitting', () => {
  it('keeps the paper’s order unless it is given a way to shuffle', () => {
    expect(beginSitting(PAPER).questions).toBe(PAPER.questions);

    const sitting = beginSitting(PAPER, () => 0);
    expect(sitting.questions.map((q) => q.id)).toEqual(['several', 'last', 'one']);
    expect(sitting.questions[2].options.map((o) => o.id)).toEqual(['b', 'c', 'a']);
    expect(PAPER.questions.map((q) => q.id)).toEqual(['one', 'several', 'last']);
  });

  it('shuffles without losing or repeating anything', () => {
    let seed = 7;
    const random = () => (seed = (seed * 16807) % 2147483647) / 2147483647;
    expect(shuffled([1, 2, 3, 4, 5, 6], random).sort()).toEqual([1, 2, 3, 4, 5, 6]);
  });

  it('replaces the choice of a question that takes one answer', () => {
    const [one] = PAPER.questions;
    let sitting = beginSitting(PAPER);
    expect(isAnswered(sitting, one)).toBe(false);

    sitting = choose(choose(sitting, one, 'a'), one, 'c');
    expect(sitting.chosen['one']).toEqual(['c']);
    expect(isAnswered(sitting, one)).toBe(true);
  });

  it('switches options on and off where several apply', () => {
    const several = PAPER.questions[1];
    let sitting = choose(choose(beginSitting(PAPER), several, 'a'), several, 'b');
    expect(sitting.chosen['several']).toEqual(['a', 'b']);

    sitting = choose(choose(sitting, several, 'a'), several, 'b');
    expect(isAnswered(sitting, several)).toBe(false);
  });

  it('hands in what was chosen with the version of the paper', () => {
    const sitting = choose(beginSitting(PAPER), PAPER.questions[0], 'b');
    expect(answersOf(sitting)).toEqual({ version: 4, chosen: { one: ['b'] } });
    expect(answersOf(sitting, { one: 3 }).seconds).toEqual({ one: 3 });
  });

  it('needs the pass mark rounded up to whole questions', () => {
    expect(neededToPass(PAPER)).toBe(3);
    expect(neededToPass({ passPercent: 80, questions: Array(35).fill(PAPER.questions[0]) })).toBe(28);
  });
});
