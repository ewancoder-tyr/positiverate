import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { ApiService } from '../api.service';
import { ExercisePage } from '../pages/exercise.page';
import { ExamStanding, SittingDetail } from '../api/contracts';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { ADVANCED } from '../testing/syllabus-files.spec-helper';

const syllabus = realSyllabus();
const inStage = (n: number) => syllabus.lessons.filter((l) => l.stage === n);
const milestone = (n: number) => inStage(n).at(-1)!;
const before = (n: number) => inStage(n).slice(0, -1).map((l) => l.id);

describe('MilestoneLesson', () => {
  it('ends every stage', () => {
    for (const stage of syllabus.course.stages) {
      expect(inStage(stage.number).filter((l) => l.kind === 'milestone')).toEqual([milestone(stage.number)]);
      expect(milestone(stage.number).milestone?.canDo.length).toBeGreaterThan(2);
    }
  });

  it('is locked until the stage is flown', async () => {
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: milestone(1).id }, done: before(1).slice(0, 3) });
    expect(page.element.textContent).toContain('opens when the earlier ones are done');
  });

  it('congratulates, lists what the student can now do, and opens the next stage once marked', async () => {
    // A stage whose milestone has no exam yet: with one, the page is the exam until it is passed. Every stage of
    // C172 PPL: First Solo has its exam, so this is a stage of C172 PPL: Advanced.
    const syllabus = realSyllabus(ADVANCED);
    const inStage = (stage: number) => syllabus.lessons.filter((l) => l.stage === stage);
    const milestone = (stage: number) => inStage(stage).at(-1)!;
    const before = (stage: number) => inStage(stage).slice(0, -1).map((l) => l.id);
    const n = syllabus.course.stages.find((stage) => !milestone(stage.number).exam && inStage(stage.number + 1).length > 0)!.number;
    const earlier = syllabus.lessons.filter((l) => l.stage < n).map((l) => l.id);
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: milestone(n).id }, done: [...earlier, ...before(n)] });
    expect(page.texts('h1')).toEqual([milestone(n).title]);
    expect(page.texts('.can-do.reached li')).toEqual(milestone(n).milestone!.canDo);
    expect(page.element.querySelector('.onward a.next-ex')).toBeNull();

    page.element.querySelector<HTMLButtonElement>('.onward button.primary')!.click();
    await page.settle();
    expect(page.element.querySelector('.onward a.next-ex')?.getAttribute('href')).toBe(`/exercises/${inStage(n + 1)[0].id}`);
  });

  it('doesn’t congratulate on an unfinished stage when locking is off', async () => {
    const page = await showPage(ExercisePage, { syllabus, inputs: { id: milestone(1).id }, done: before(1).slice(0, 3), preferences: { lockLessons: false } });
    expect(page.element.querySelectorAll('.left li')).toHaveLength(before(1).length - 3);
    expect(page.element.querySelector('.can-do.reached')).toBeNull();
    expect(page.element.querySelector('.onward')).toBeNull();
  });

  describe('of a stage with an exam', () => {
    const paper = {
      id: 'stage-01', title: 'Stage 1 exam', version: 1, passPercent: 50,
      questions: [{ id: 'q', text: 'What does the elevator do?', multiple: false, options: [{ id: 'a', text: 'Pitch' }, { id: 'b', text: 'Roll' }] }],
    };
    const graded = (chosen: string): SittingDetail => ({
      id: 's1', takenAt: '2026-11-16T10:00:00Z',
      result: {
        examId: 'stage-01', version: 1, correct: chosen === 'a' ? 1 : 0, total: 1, percent: chosen === 'a' ? 100 : 0, passPercent: 50, passed: chosen === 'a', topics: [],
        questions: [{ id: 'q', text: paper.questions[0].text, multiple: false, answered: true, correct: chosen === 'a', why: 'It moves the tail.', options: paper.questions[0].options.map((o) => ({ ...o, correct: o.id === 'a', chosen: o.id === chosen })) }],
      },
    });

    /** A server that grades the one question, keeps the sittings, and marks the lesson done on a pass, as the real one does. */
    async function open(done: string[], earlier: SittingDetail[] = []) {
      const sittings = [...earlier];
      const standing = (): ExamStanding => ({
        paper, passed: sittings.some((s) => s.result.passed),
        sittings: sittings.map((s) => ({ id: s.id, takenAt: s.takenAt, version: 1, correct: s.result.correct, total: 1, percent: s.result.percent, passed: s.result.passed })),
      });
      const page = await showPage(ExercisePage, {
        syllabus, inputs: { id: milestone(1).id }, done,
        api: {
          exam: () => Promise.resolve(standing()),
          examSitting: () => Promise.resolve(sittings[0]),
          sitExam: async (_id, answers) => {
            const sitting = graded(answers.chosen['q'][0]);
            sittings.unshift(sitting);
            if (sitting.result.passed) await TestBed.inject(ApiService).setLessonDone(milestone(1).id, true);
            return sitting;
          },
        },
      });
      const press = async (text: string) => {
        const button = [...page.element.querySelectorAll('button')].find((b) => b.textContent?.includes(text));
        if (!button) throw new Error(`No button "${text}" in: ${page.element.textContent}`);
        button.click();
        await page.settle();
      };
      return { page, press };
    }

    it('is the exam until that is passed', async () => {
      const { page, press } = await open(before(1));
      expect(milestone(1).exam).toBe('stage-01');
      expect(page.element.querySelector('.can-do')).toBeNull();

      await press('Start the exam');
      await press('Roll');
      await press('Hand in');
      expect(page.texts('.verdict .outcome')).toEqual(['Not passed']);
      expect(page.element.textContent).not.toContain('It moves the tail.');
      await press('Show the answers');
      expect(page.element.textContent).toContain('It moves the tail.');
      expect(page.student().done[milestone(1).id]).toBeUndefined();

      await press('Take the exam again');
      await press('Pitch');
      await press('Hand in');
      expect(page.texts('.passed-line .ok')).toEqual(['✓ Exam passed']);
      expect(page.student().done[milestone(1).id]).toBeDefined();
      expect(page.texts('h1')).toEqual([milestone(1).title]);
      expect(page.texts('.can-do.reached li')).toEqual(milestone(1).milestone!.canDo);
      expect(page.element.querySelector('.onward a.next-ex')?.getAttribute('href')).toBe(`/exercises/${inStage(2)[0].id}`);
    });

    it('can be marked done without sitting the exam, which is then offered as not taken', async () => {
      const { page, press } = await open(before(1));
      await press('Mark as done');
      expect(page.student().done[milestone(1).id]).toBeDefined();
      expect(page.texts('.can-do.reached li')).toEqual(milestone(1).milestone!.canDo);
      expect(page.element.textContent).toContain('Exam not taken.');
      expect(page.element.querySelector('.onward a.next-ex')?.getAttribute('href')).toBe(`/exercises/${inStage(2)[0].id}`);
    });

    it('folds down to the result once passed, with a log whose lines open the answers', async () => {
      const { page, press } = await open([...before(1), milestone(1).id], [graded('a')]);
      expect(page.texts('.passed-line .ok')).toEqual(['✓ Exam passed']);
      expect(page.element.querySelector('app-exam-runner')).toBeNull();

      await press('Pass');
      await press('Show the answers');
      expect(page.texts('.answer .tag')).toEqual(['Your answer, correct']);
    });

    it('offers the exam to a student who finished the stage before it had one', async () => {
      const { page, press } = await open([...before(1), milestone(1).id]);
      expect(page.element.textContent).toContain('Exam not taken.');
      await press('Take the exam');
      expect(page.element.querySelector('app-exam-runner')).not.toBeNull();
    });
  });
});
