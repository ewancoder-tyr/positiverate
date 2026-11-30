import { Component, input } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { Router } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';
import { AttemptDetail, Mark, MarksResponse } from '../api.service';
import { FlightReplay, ReplaySources } from 'replay';
import { DebriefLessons } from '../debrief-lessons.service';
import { ProgressService } from '../progress.service';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import recorded from '../testing/fixtures/attempt-two-tries.json';
import { AttemptPage } from './attempt.page';

/** Stands in for the 3D replay, which needs a graphics card. */
@Component({ selector: 'app-flight-replay', template: '' })
class ReplayStub {
  readonly flight = input<unknown>();
  readonly unavailable = input(false);
  readonly sources = input<unknown>();
  readonly preferences = input<unknown>();
  readonly tasks = input<unknown>();
  readonly tryStarts = input<number[]>([]);
  readonly repeats = input<unknown>();
  seekTo = vi.fn();
}

const syllabus = realSyllabus();
/** A real recording of straight-and-level flight: two tries, both passed, the second with the better score. */
const TWO_TRIES = recorded as unknown as AttemptDetail;
const lesson = syllabus.lessons.find((l) => l.id === TWO_TRIES.exerciseId)!;
const TRIES = TWO_TRIES.grade!.tries!;

function failing(): AttemptDetail {
  const attempt = structuredClone(TWO_TRIES);
  const only = attempt.grade!.tries![0];
  only.grade.passed = false;
  only.grade.tasks[0].passed = false;
  only.grade.tasks[0].checks[2] = { ...only.grade.tasks[0].checks[2], status: 'fail', actual: '180 ft from start' };
  attempt.grade = { ...only.grade, tries: [only] };
  attempt.summary = { passed: false, waivedCount: 0, taskPassed: { main: false }, tries: [{ passed: false, waivedCount: 0, taskPassed: { main: false } }] };
  return attempt;
}

/** With the replay, the charts, and the telemetry on show, unless the test asks for the debrief with the analysis switched off. */
function show(attempt: AttemptDetail | null, api: Record<string, unknown> = {}, done: string[] = [], analyze = true) {
  return showPage(AttemptPage, {
    syllabus,
    prepare: () => TestBed.overrideComponent(AttemptPage, { remove: { imports: [FlightReplay] }, add: { imports: [ReplayStub] } }),
    inputs: { id: 'a1' },
    done,
    stored: { 'debrief.analyze': String(analyze) },
    api: { ...(attempt ? { attempt: () => Promise.resolve(attempt) } : {}), ...api },
  });
}

describe('AttemptPage', () => {
  it('gives the verdict and the best score of a passed recording, and marks the lesson as done', async () => {
    const page = await show(TWO_TRIES);
    expect(page.texts('h1')).toEqual([lesson.title]);
    expect(page.texts('.verdict')[0]).toContain('✓ Passed');
    expect(page.texts('.verdict')[0]).toContain(`${TWO_TRIES.grade!.score.toFixed(0)}/100`);
    expect(page.texts('.verdict')[0]).toContain('best of 2 tries');
    expect(TestBed.inject(ProgressService).isDone(lesson.id)).toBe(true);
  });

  it('gives a pass with a check only within its relaxed limits as passed with notes, in amber, and marks that check as noted', async () => {
    const attempt = structuredClone(TWO_TRIES);
    // The recording's grade and each try's, which the debrief's table reads.
    for (const grade of [attempt.grade!, ...attempt.grade!.tries!.map((t) => t.grade)]) {
      const check = grade.tasks[0].checks[2];
      grade.tasks[0].checks[2] = { ...check, status: 'noted', expected: `${check.expected} (with a note: wider)` };
    }
    const page = await show(attempt);
    expect(page.texts('.verdict')[0]).toContain('✓ Passed with notes');
    expect(page.element.querySelector('.verdict')?.classList.contains('noted')).toBe(true);
    expect(page.element.querySelector('.verdict')?.classList.contains('pass')).toBe(false);
    expect(page.texts('td.result.noted').map((t) => t.trim())).toEqual(['✓ Noted']);
  });

  it('keeps the lesson’s trail and tabs, with a fourth tab, Debrief, as the open one', async () => {
    const page = await show(TWO_TRIES);
    expect(page.texts('.crumbs span').join(' ')).toContain(lesson.title);
    const tabs = [...page.element.querySelectorAll('.lesson-tabs a')];
    expect(tabs.map((t) => t.textContent)).toEqual(['Fly the lesson', 'What is graded', 'Recordings', 'Debrief']);
    expect(tabs.map((t) => t.getAttribute('href'))).toEqual([`/exercises/${lesson.id}`, `/exercises/${lesson.id}/graded`, `/exercises/${lesson.id}/recordings`, `/attempts/a1`]);
    expect(tabs.filter((t) => t.classList.contains('active')).map((t) => t.textContent)).toEqual(['Debrief']);
  });

  it('keeps the trail and tabs up while the recording loads, where the lesson is already known, and shows that it is loading', async () => {
    TestBed.inject(DebriefLessons).remember('a1', lesson.id);
    let arrive!: (a: AttemptDetail) => void;
    const page = await show(null, { attempt: () => new Promise<AttemptDetail>((r) => (arrive = r)) });
    expect(page.texts('.lesson-tabs a')).toEqual(['Fly the lesson', 'What is graded', 'Recordings', 'Debrief']);
    expect(page.texts('app-loading-flight p')).toEqual(['Standby, loading the recording.']);
    arrive(TWO_TRIES);
    await page.settle();
    expect(page.element.querySelector('app-loading-flight')).toBeNull();
    expect(page.element.querySelectorAll('.lesson-tabs')).toHaveLength(1);
    expect(page.texts('h1')).toEqual([lesson.title]);
  });

  it('shows the assessment of each task, item by item', async () => {
    const page = await show(TWO_TRIES);
    const checks = TRIES[0].grade.tasks[0].checks;
    expect(page.texts('table.checks tbody th')).toEqual(checks.map((c) => c.label));
    expect(page.texts('table.checks td.result')).toEqual(checks.map(() => '✓ Pass'));
    expect(page.element.querySelectorAll('app-line-chart')).toHaveLength(syllabus.exercises.find((e) => e.exerciseId === lesson.id)!.focus.length);
  });

  it('is the verdict, the short theory of what was flown, and the assessment once the analysis is switched off, and one switch brings it back', async () => {
    const page = await show(TWO_TRIES, {}, [], false);
    expect(page.element.querySelector('app-line-chart, app-flight-replay, app-telemetry-explorer')).toBeNull();
    expect(page.texts('.lesson-theory dt')).toEqual(['What you did', 'How it should have felt', 'What was happening']);
    expect(page.texts('.lesson-theory dd')).toEqual([lesson.inBrief!.do, lesson.inBrief!.feel, lesson.inBrief!.why]);
    expect(page.element.querySelector('table.checks')).not.toBeNull();

    page.element.querySelector<HTMLInputElement>('.analyze-toggle input')!.click();
    await page.settle();
    expect(page.element.querySelector('app-line-chart')).not.toBeNull();
    expect(page.element.querySelector('app-flight-replay')).not.toBeNull();
    expect(localStorage.getItem('positiverate.debrief.analyze')).toBe('true');
  });

  it('asks what the student observed only where the task has something to observe', async () => {
    const page = await show(TWO_TRIES);
    expect(syllabus.exercises.find((e) => e.exerciseId === lesson.id)!.tasks[0].notice).toEqual([]);
    expect(page.texts('.debrief h3')).toEqual(['Assessment']);
  });

  it('shows each try on its own, and moves the replay to the one selected', async () => {
    const page = await show(TWO_TRIES);
    const [first, second] = TRIES;
    expect(page.texts('.choice button')).toEqual([`Try 1: ✓ ${first.grade.score.toFixed(0)}`, `Try 2: ✓ ${second.grade.score.toFixed(0)}`]);
    await page.click(`Try 2: ✓ ${second.grade.score.toFixed(0)}`);
    expect(page.texts('.choice button.on')).toEqual([`Try 2: ✓ ${second.grade.score.toFixed(0)}`]);
    expect(page.texts('.debrief .result')[0]).toContain(second.grade.tasks[0].score.toFixed(0));
  });

  it('opens on the best try of a part not passed, not on a part that was', async () => {
    const attempt = structuredClone(TWO_TRIES);
    const second = attempt.grade!.tries![1];
    second.grade.passed = false;
    attempt.summary!.tries![1] = { ...attempt.summary!.tries![1], passed: false };
    attempt.grade!.parts = [
      { partId: 'first', bestTry: 1, passed: true, score: TRIES[0].grade.score, tries: 1 },
      { partId: 'second', bestTry: 2, passed: false, score: second.grade.score, tries: 1 },
    ];
    const page = await show(attempt);
    expect(page.texts('.choice button.on')).toEqual([`Try 2: ✗ ${second.grade.score.toFixed(0)}`]);
  });

  it('leads on to the next lesson after a pass, and offers a retry first after a fail', async () => {
    const next = syllabus.lessons[syllabus.lessons.indexOf(lesson) + 1];
    const before = syllabus.lessons.slice(0, syllabus.lessons.indexOf(lesson)).map((l) => l.id);
    const passed = await show(TWO_TRIES, {}, before);
    expect(passed.element.querySelector('.debrief-actions .primary')?.getAttribute('href')).toBe(`/exercises/${next.id}`);
    const failed = await show(failing(), {}, before);
    expect(failed.texts('.verdict')[0]).toContain('✗ Not passed');
    expect(failed.texts('.debrief-actions .primary')).toEqual(['Retry']);
    expect(failed.element.querySelector('.debrief-actions a[href="/exercises/' + next.id + '"]')).toBeNull();
  });

  it('lets the student accept a failed item, which the server then counts as passed', async () => {
    const answer: MarksResponse = {
      marks: [{ kind: 'waiver', try: 1, taskId: 'main', itemId: 'altitude', value: true }],
      summary: { passed: true, waivedCount: 1, taskPassed: { main: true }, tries: [{ passed: true, waivedCount: 1, taskPassed: { main: true } }] },
    };
    const setMark = vi.fn((_id: string, _mark: Mark) => Promise.resolve(answer));
    const page = await show(failing(), { setMark });
    expect(page.texts('td.result:not(.pass)')[0]).toContain('✗ Fail');
    await page.click('Accept');
    expect(setMark).toHaveBeenCalledWith(TWO_TRIES.id, { kind: 'waiver', try: 1, taskId: 'main', itemId: 'altitude', value: true });
    // The verdict keeps its own colour, and a blue mark beside it says an item was accepted; the item is blue too, not the grader's green.
    expect(page.texts('.verdict')[0]).toContain('✓ Passed');
    expect(page.element.querySelector('.verdict')?.classList.contains('pass')).toBe(true);
    expect(page.texts('.verdict .accepted-mark')).toEqual(['· 1 accepted']);
    expect(page.texts('td.result.accepted').map((t) => t.trim())).toEqual(['✓ Accepted Undo']);
    expect(page.element.querySelector('td.result.accepted.pass')).toBeNull();
    expect(page.text()).toContain('You accepted 1 failed item.');
    expect(page.texts('.waive')).toEqual(['Undo']);
  });

  it('reads the flight and hands it to the replay, once each time the replay comes on the page', async () => {
    const flight = [{ simTimeS: 100, latitudeDeg: 40, longitudeDeg: -100, altitudeFtMsl: 3000 }, { simTimeS: 101, latitudeDeg: 40, longitudeDeg: -100.001, altitudeFtMsl: 3000 }];
    const replay = vi.fn(() => Promise.resolve(flight));
    const page = await show(TWO_TRIES, { replay });
    const shown = () => page.fixture.debugElement.query(By.directive(ReplayStub))?.componentInstance as ReplayStub | undefined;
    expect(replay.mock.calls).toEqual([[TWO_TRIES.id]]);
    expect(shown()!.flight()).toBe(flight);
    expect(shown()!.unavailable()).toBe(false);
    expect(shown()!.sources()).toMatchObject({ aircraftModel: 'models/c172p/c172p.glb' });
    expect((shown()!.sources() as ReplaySources).terrain!.tileUrl(10, 163, 395)).toBe('api/terrain/10/163/395.png');

    const analyze = page.element.querySelector<HTMLInputElement>('.analyze-toggle input')!;
    analyze.click();
    await page.settle();
    expect(shown()).toBeUndefined();
    analyze.click();
    await page.settle();
    expect(replay).toHaveBeenCalledTimes(2);
    expect(shown()!.flight()).toBe(flight);
  });

  it('tells the replay when the flight cannot be read', async () => {
    const page = await show(TWO_TRIES, { replay: () => Promise.reject(new Error('gone')) });
    const shown = page.fixture.debugElement.query(By.directive(ReplayStub)).componentInstance as ReplayStub;
    expect(shown.flight()).toBeNull();
    expect(shown.unavailable()).toBe(true);
  });

  it('charts any recorded field on request, and takes it away again', async () => {
    const series = vi.fn(() => Promise.resolve([{ t: 100, v: 1 }, { t: 101, v: 2 }]));
    const page = await show(TWO_TRIES, { series });
    const before = page.element.querySelectorAll('app-line-chart').length;
    const field = page.element.querySelector<HTMLButtonElement>('.field-list button')!;
    field.click();
    await page.settle();
    expect(series).toHaveBeenCalledWith('a1', TWO_TRIES.fields[0]);
    expect(page.element.querySelectorAll('app-line-chart')).toHaveLength(before + 1);
    field.click();
    await page.settle();
    expect(page.element.querySelectorAll('app-line-chart')).toHaveLength(before);
  });

  it('deletes the recording once the student confirms, and goes back to the exercise', async () => {
    const deleteAttempt = vi.fn(() => Promise.resolve());
    const page = await show(TWO_TRIES, { deleteAttempt });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await page.click('Delete this recording');
    expect(deleteAttempt).not.toHaveBeenCalled();

    confirm.mockReturnValue(true);
    await page.click('Delete this recording');
    expect(deleteAttempt).toHaveBeenCalledWith(TWO_TRIES.id);
    expect(navigate).toHaveBeenCalledWith(['/exercises', TWO_TRIES.exerciseId]);
    confirm.mockRestore();
  });

  it('starts another recording on Retry and goes back to the exercise', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a2' }));
    const page = await show(failing(), { startAttempt });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await page.click('Retry');
    expect(startAttempt).toHaveBeenCalledWith(lesson.id, { autoEnd: false, partId: undefined, cues: true, level: 1, climb: true });
    expect(navigate).toHaveBeenCalledWith(['/exercises', lesson.id]);
  });

  it('retries at the level the recording began at', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a2' }));
    const atTwo = failing();
    const tries = atTwo.grade!.tries!.map((t) => ({ ...t, grade: { ...t.grade, level: 2 } }));
    const page = await show({ ...atTwo, grade: { ...atTwo.grade!, level: 2, tries } }, { startAttempt });
    expect(page.texts('app-level-badge .name')).toEqual(['Level 2 · Steady']);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    await page.click('Retry');
    expect(startAttempt).toHaveBeenCalledWith(lesson.id, { autoEnd: false, partId: undefined, cues: true, level: 2, climb: true });
  });

  it('shows no badge for a recording flown at level 1, and says when a pass took it higher', async () => {
    const plain = await show(TWO_TRIES);
    expect(plain.element.querySelector('app-level-badge')).toBeNull();
    const tries = TWO_TRIES.grade!.tries!.map((t, i) => ({ ...t, grade: { ...t.grade, level: i + 1 } }));
    const climbed = await show({ ...TWO_TRIES, grade: { ...TWO_TRIES.grade!, tries } });
    expect(climbed.element.querySelector('app-level-badge')).toBeNull();
    expect(climbed.text()).toContain('Climbed to level 2, Steady, after a pass.');
  });

  it('shows why a retry could not start', async () => {
    const page = await show(failing(), { startAttempt: () => Promise.reject(new Error('X-Plane is not connected.')) });
    await page.click('Retry');
    expect(page.texts('.problem')).toEqual(['X-Plane is not connected.']);
  });

  it('says so when a recording never finished, and when it cannot be read', async () => {
    const unfinished = await show({ ...TWO_TRIES, status: 'abandoned', grade: undefined, summary: undefined });
    expect(unfinished.texts('.verdict')).toEqual(['This recording never finished.']);
    expect(unfinished.element.querySelector('app-flight-replay')).toBeNull();
    const missing = await show(null);
    expect(missing.text()).toContain('The server isn’t running.');
  });
});
