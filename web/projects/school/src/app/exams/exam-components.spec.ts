import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { ExamAnswers, ExamPaper, ExamResult } from './exam';
import { ExamReview } from './exam-review';
import { ExamRunner } from './exam-runner';

const PAPER: ExamPaper = {
  id: 'test', title: 'Test exam', version: 2, passPercent: 50, intro: 'Two questions.',
  questions: [
    { id: 'one', text: 'One?', multiple: false, topic: 'Singles', options: [{ id: 'a', text: 'Alpha' }, { id: 'b', text: 'Bravo' }] },
    { id: 'several', text: 'Several?', multiple: true, options: [{ id: 'a', text: 'Charlie' }, { id: 'b', text: 'Delta' }] },
  ],
};

const RESULT: ExamResult = {
  examId: 'test', version: 2, correct: 1, total: 2, percent: 50, passPercent: 50, passed: true,
  topics: [{ topic: 'Singles', correct: 1, total: 1 }, { topic: 'Pairs', correct: 0, total: 1 }],
  questions: [
    { id: 'one', text: 'One?', multiple: false, answered: true, correct: true, why: 'Because alpha.', options: [{ id: 'a', text: 'Alpha', correct: true, chosen: true }, { id: 'b', text: 'Bravo', correct: false, chosen: false }] },
    { id: 'several', text: 'Several?', multiple: true, answered: true, correct: false, options: [{ id: 'a', text: 'Charlie', correct: true, chosen: false }, { id: 'b', text: 'Delta', correct: false, chosen: true }] },
  ],
};

@Component({
  imports: [ExamRunner, ExamReview],
  template: `
    @if (result) { <app-exam-review [result]="result" /> } @else { <app-exam-runner [paper]="paper" [shuffle]="false" (handedIn)="answers = $event" /> }
  `,
})
class Host {
  paper = PAPER;
  result: ExamResult | null = null;
  answers: ExamAnswers | null = null;
}

async function show(result: ExamResult | null = null) {
  const fixture = TestBed.createComponent(Host);
  fixture.componentInstance.result = result;
  await fixture.whenStable();
  const el: HTMLElement = fixture.nativeElement;
  const button = (text: string) => [...el.querySelectorAll('button')].find((b) => b.textContent?.includes(text))!;
  const press = async (text: string) => {
    button(text).click();
    await fixture.whenStable();
  };
  const texts = (selector: string) => [...el.querySelectorAll(selector)].map((e) => e.textContent?.replace(/\s+/g, ' ').trim());
  return { host: fixture.componentInstance, el, button, press, texts, settle: () => fixture.whenStable() };
}

describe('ExamRunner', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('says what the exam asks for before it starts', async () => {
    const { el, texts } = await show();
    expect(texts('h2')).toEqual(['Test exam']);
    expect(texts('.readouts div')).toEqual(['Questions2', 'To pass1 50%', 'Time limitNone']);
    expect(el.querySelector('.option')).toBeNull();
  });

  it('asks one question at a time, and only moves on from an answered one', async () => {
    const { button, press, texts } = await show();
    await press('Start the exam');
    expect(texts('h2')).toEqual(['One?']);
    expect(texts('.strip span')).toEqual(['Q 01/02', 'Singles']);
    expect(button('Next').disabled).toBe(true);

    await press('Bravo');
    await press('Next');
    expect(texts('h2')).toEqual(['Several?']);
    expect(button('Hand in').disabled).toBe(true);
  });

  it('keeps an answer when going back, and hands in everything chosen', async () => {
    const { host, el, press } = await show();
    await press('Start the exam');
    await press('Alpha');
    await press('Bravo');
    await press('Next');
    await press('Charlie');
    await press('Delta');
    await press('Back');
    expect(el.querySelector('.option.chosen')?.textContent).toContain('Bravo');
    expect(el.querySelector('.option.chosen')?.getAttribute('role')).toBe('radio');

    await press('Next');
    expect([...el.querySelectorAll('.option')].map((o) => o.getAttribute('aria-checked'))).toEqual(['true', 'true']);
    await press('Hand in');
    expect(host.answers).toMatchObject({ version: 2, chosen: { one: ['b'], several: ['a', 'b'] } });
    expect(Object.keys(host.answers!.seconds!).sort()).toEqual(['one', 'several']);
  });

  it('takes the keys: a letter or a number chooses, Enter goes on, the left arrow goes back', async () => {
    const { host, press, texts, settle } = await show();
    const type = async (key: string) => {
      document.dispatchEvent(new KeyboardEvent('keydown', { key }));
      await settle();
    };
    await type('a');
    expect(texts('h2')).toEqual(['Test exam']);

    await press('Start the exam');
    await type('Enter');
    expect(texts('h2')).toEqual(['One?']);
    await type('b');
    await type('Enter');
    await type('1');
    await type('ArrowLeft');
    expect(texts('h2')).toEqual(['One?']);
    await type('Enter');
    await type('Enter');
    expect(host.answers?.chosen).toEqual({ one: ['b'], several: ['a'] });
  });
});

describe('ExamReview', () => {
  beforeEach(() => TestBed.resetTestingModule());

  it('gives the verdict, the score, and each topic', async () => {
    const { texts } = await show(RESULT);
    expect(texts('.verdict .outcome')).toEqual(['Passed']);
    expect(texts('.verdict .score')).toEqual(['1 of 2 correct · 1 needed']);
    expect(texts('.readouts div')).toEqual(['Score50%', 'Correct1/2']);
    expect(texts('.topics li')).toEqual(['Singles1/1', 'Pairs0/1']);
  });

  it('keeps the answers out of sight until asked, so a retake isn’t spoiled', async () => {
    const { el, press, texts } = await show(RESULT);
    expect(el.querySelector('.legs')).toBeNull();
    expect(el.querySelector('.answer')).toBeNull();
    expect(el.textContent).not.toContain('Because alpha.');

    await press('Show the answers');
    expect(texts('.legs button')).toEqual(['01', '02']);
    await press('Hide the answers');
    expect(el.querySelector('.answer')).toBeNull();
  });

  it('shows what was chosen, what was correct, and why', async () => {
    const { press, texts } = await show(RESULT);
    await press('Show the answers');
    expect(texts('.answer .tag')).toEqual(['Your answer, correct', 'Correct answer', 'Your answer']);
    expect(texts('.answer .why')).toEqual(['Because alpha.']);
  });

  it('can show only the questions missed', async () => {
    const { el, press, texts, settle } = await show(RESULT);
    await press('Show the answers');
    el.querySelector<HTMLInputElement>('.only input')!.click();
    await settle();
    expect(texts('.answer .text')).toEqual(['Several?']);
  });

  it('shows the time taken where it was kept', async () => {
    const timed = { ...RESULT, seconds: 84, questions: RESULT.questions.map((q, i) => ({ ...q, seconds: i ? 70.4 : 13.6 })) };
    const { press, texts } = await show(timed);
    await press('Show the answers');
    expect(texts('.readouts div').slice(2)).toEqual(['Time1:24', 'Per question42 s']);
    expect(texts('.answer .head')[1]).toBe('Q0270 s✗ Missed');
  });

  it('says so when the exam was not passed', async () => {
    const { texts } = await show({ ...RESULT, passed: false });
    expect(texts('.verdict .outcome')).toEqual(['Not passed']);
  });
});
