import { describe, expect, it } from 'vitest';
import { LiveAttempt, LiveState } from '../api.service';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { NAVIGATION } from '../testing/syllabus-files.spec-helper';
import { stepsOf } from '../syllabus.service';
import { FlyPage } from './fly.page';

// C172 PPL: Visual navigation has an exercise flown on the ground, step by step, each step with its targets.
const syllabus = realSyllabus(NAVIGATION);
const spec = syllabus.exercises.find((e) => e.exerciseId === 'shutdown')!;
const task = spec.tasks[0];
const steps = stepsOf(task)!;
const CONNECTED: LiveState = { connected: true, flightId: 'f1', prompts: [] };

/** A recording on the given step, with the server's word on each target. */
function recording(stepIndex: number, goals: { field: string; op: string; value: number; tol?: number; actual?: number; met: boolean }[], over: Partial<LiveAttempt> = {}): LiveAttempt {
  const current = { stepId: steps[stepIndex].id, heldS: 3, holdSeconds: 10, elapsedS: 8, goals };
  return {
    id: 'a1',
    courseId: NAVIGATION,
    exerciseId: spec.exerciseId,
    elapsedS: 42,
    tryNumber: 1,
    done: false,
    autoEnd: false,
    partId: 'main',
    parts: [],
    guide: [{ taskId: task.id, current: stepIndex, complete: false }],
    grade: { tasks: [{ taskId: task.id, status: 'unfinished', passed: false, score: 0, milestones: [], refs: [], marks: [], checks: [], current }] } as unknown as LiveAttempt['grade'],
    ...over,
  };
}

async function show(state: LiveState | null, id?: string) {
  const page = await showPage(FlyPage, { syllabus, inputs: id ? { id } : {} });
  page.live.state.set(state);
  await page.settle();
  return page;
}

describe('FlyPage', () => {
  it('says so when nothing is being recorded and no lesson was named', async () => {
    const page = await show(CONNECTED);
    expect(page.texts('.say')).toEqual(['No exercise is being recorded.']);
    expect(page.texts('.link-state')).toEqual(['Not recording']);
  });

  it('shows the first step and its targets of the lesson it was opened for, and no theory', async () => {
    const page = await show(CONNECTED, spec.exerciseId);
    expect(page.texts('.place')).toEqual([`Step 1 of ${task.guide.length}`]);
    expect(page.texts('.say')).toEqual([task.guide[0].say]);
    expect(page.element.querySelector('.goals.live')).toBeNull();
    expect(page.element.querySelector('.brief')).toBeNull();
  });

  it('follows the step being flown: readings against targets, the needle, and the hold time', async () => {
    const page = await show({
      ...CONNECTED,
      attempt: recording(0, [
        { field: 'altitudeFtMsl', op: 'within', value: 100, actual: 150, met: false },
        { field: 'bankDeg', op: 'abs<=', value: 4, actual: 1, met: true },
        { field: 'airspeedKt', op: '>=', value: 90, actual: 101, met: true },
      ]),
    });
    expect(page.texts('.link-state')).toEqual(['Recording · 42 s']);
    expect(page.texts('.goals .label')).toEqual(['Altitude', 'Bank', 'Airspeed']);
    expect(page.texts('.goals .actual')).toEqual(['+150 ft', '1° right', '101 kts']);
    expect([...page.element.querySelectorAll('.goals li')].map((li) => li.classList.contains('met'))).toEqual([false, true, true]);
    // 150 ft in a ±100 ft margin is one and a half margins high. "At least" has no middle to aim at, so no needle.
    expect([...page.element.querySelectorAll<HTMLElement>('.needle')].map((n) => n.style.left)).toEqual(['87.5%', '56.25%']);
    expect(page.texts('.hold-text')).toEqual(['Waiting for every target to be met']);
    expect(page.texts('.upcoming')).toEqual([`Next: ${task.guide[1].say}`]);
  });

  /** Flown without help: a step due for this many seconds, with an altitude missed, an airspeed met, and a bank missed that it doesn't wait for. */
  function stuck(elapsedS: number): LiveAttempt {
    const attempt = recording(
      0,
      [
        { field: 'altitudeFtMsl', op: 'within', value: 100, actual: 150, met: false },
        { field: 'airspeedKt', op: '>=', value: 90, actual: 101, met: true },
        { field: 'bankDeg', op: 'abs<=', value: 4, actual: 9, met: false, aim: true } as never,
      ],
      { help: false },
    );
    (attempt.grade!.tasks[0].current as { elapsedS: number }).elapsedS = elapsedS;
    return attempt;
  }

  it('without help shows only the call while a step has just come due: the list would only name the next thing to do', async () => {
    const page = await show({ ...CONNECTED, attempt: stuck(8) });
    expect(page.texts('.say')).toEqual([task.guide[0].say]);
    expect(page.element.querySelectorAll('.goals li').length).toBe(0);
    expect(page.texts('.hold-text')).toEqual([]);
  });

  it('without help, once a step is stuck, names the targets it still waits for: no readings, limits, needles, or next step', async () => {
    const page = await show({ ...CONNECTED, attempt: stuck(12) });
    expect(page.texts('.say')).toEqual([task.guide[0].say]);
    expect(page.texts('.place')).toEqual([`Step 1 of ${task.guide.length}`]);
    expect(page.texts('.goals .label')).toEqual(['Altitude']);
    expect(page.texts('.goals .actual')).toEqual(['']);
    expect(page.element.querySelectorAll('.goals .target, .needle').length).toBe(0);
    expect(page.texts('.hold-text')).toEqual(['The step waits for these']);
    expect(page.element.querySelector('.hold-bar')).toBeNull();
    expect(page.texts('.upcoming')).toEqual([]);
  });

  it('without help shows nothing below the call once every target is met', async () => {
    const page = await show({ ...CONNECTED, attempt: recording(0, [{ field: 'altitudeFtMsl', op: 'within', value: 100, actual: 20, met: true }], { help: false }) });
    expect(page.element.querySelectorAll('.goals li').length).toBe(0);
    expect(page.texts('.hold-text')).toEqual([]);
  });

  it('follows the recording even when it was opened for another lesson', async () => {
    const page = await show({ ...CONNECTED, attempt: recording(1, []) }, 'shutdown');
    expect(page.texts('.say')).toEqual([task.guide[1].say]);
    expect(page.texts('.back')).toEqual([`‹ ${syllabus.lessons.find((l) => l.id === spec.exerciseId)!.title}`]);
  });

  it('says when everything is done, and links to the debrief once the recording ends', async () => {
    const page = await show({ ...CONNECTED, attempt: recording(0, [], { done: true, tryNumber: 2 }) });
    expect(page.texts('.place')).toEqual(['All done']);
    expect(page.texts('.link-state')).toEqual(['Recording · 42 s · try 2']);
    page.live.state.set(CONNECTED);
    await page.settle();
    expect(page.element.querySelector('.ended a')?.getAttribute('href')).toBe('/attempts/a1');
  });
});
