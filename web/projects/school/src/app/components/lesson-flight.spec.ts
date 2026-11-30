import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { describe, expect, it, vi } from 'vitest';
import { LiveAttempt, LiveState } from '../api.service';
import { PartsProgressService } from '../parts-progress.service';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { EXTREME } from '../testing/syllabus-files.spec-helper';
import { LessonFlight } from './lesson-flight';

const syllabus = realSyllabus();
const spec = syllabus.exercises.find((e) => e.exerciseId === 'straight-level')!;
const controls = syllabus.exercises.find((e) => e.exerciseId === 'controls')!;
const extreme = realSyllabus(EXTREME);
const crosswind = extreme.exercises.find((e) => e.exerciseId === 'crosswind-landing')!;
const shortField = extreme.exercises.find((e) => e.exerciseId === 'short-field')!;
const engineFailure = extreme.exercises.find((e) => e.exerciseId === 'engine-failure')!;
const CONNECTED: LiveState = { connected: true, flightId: 'f1', aircraft: 'Cessna 172', prompts: [] };
const recording = (over: Partial<LiveAttempt> = {}): LiveAttempt => ({ id: 'a1', courseId: 'positive-rate-ppl', exerciseId: spec.exerciseId, elapsedS: 12, tryNumber: 1, done: false, autoEnd: false, partId: 'main', parts: [], ...over });

async function show(api: Record<string, unknown> = {}, state: LiveState | null = CONNECTED, exercise = spec) {
  const page = await showPage(LessonFlight, { syllabus, inputs: { spec: exercise, setup: ['In level flight.'] }, api: { attempts: () => Promise.resolve([]), ...api } });
  page.live.state.set(state);
  await page.settle();
  return page;
}

describe('LessonFlight', () => {
  it('before a recording shows only what must be so first and the way to begin', async () => {
    const page = await show();
    expect(page.texts('.before li')).toEqual(['In level flight.']);
    expect(page.texts('button')).toEqual(['Begin exercise', 'Reposition and begin', 'Set the weather', 'Float the overlay']);
    expect(page.element.querySelector('.link-state, .part-choice, app-step-targets')).toBeNull();
  });

  it('cannot begin until X-Plane is connected, and says why', async () => {
    const page = await show({}, { connected: false });
    expect(page.texts('.link-state')).toEqual(['X-Plane not connected']);
    expect(page.element.querySelector<HTMLButtonElement>('.begin')?.disabled).toBe(true);
    page.live.serverDown.set(true);
    await page.settle();
    expect(page.texts('.link-state')).toEqual(['Server not running']);
  });

  it('begins a recording from where the aircraft is', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a1' }));
    const setUpAndWait = vi.fn(() => Promise.resolve());
    const page = await show({ startAttempt, setUpAndWait });
    await page.click('Begin exercise');
    expect(startAttempt).toHaveBeenCalledWith(spec.exerciseId, { autoEnd: false, partId: undefined, cues: true, level: 1, climb: true });
    expect(setUpAndWait).not.toHaveBeenCalled();
  });

  it('repositions the aircraft first, but only once the student confirms', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a1' }));
    const setUpAndWait = vi.fn(() => Promise.resolve());
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    const page = await show({ startAttempt, setUpAndWait });
    await page.click('Reposition and begin');
    expect(setUpAndWait).not.toHaveBeenCalled();
    await page.click('Reposition and begin');
    expect(setUpAndWait).toHaveBeenCalledWith(spec.exerciseId, undefined);
    expect(startAttempt).toHaveBeenCalledOnce();
    confirm.mockRestore();
  });

  it('sets the weather with a button of its own, once the student confirms, and neither places the aircraft nor begins', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a1' }));
    const setUpAndWait = vi.fn(() => Promise.resolve());
    const setWeatherAndWait = vi.fn(() => Promise.resolve());
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    const page = await show({ startAttempt, setUpAndWait, setWeatherAndWait });
    await page.click('Set the weather');
    expect(setWeatherAndWait).not.toHaveBeenCalled();
    await page.click('Set the weather');
    expect(confirm.mock.calls[1][0]).toContain('clear sky, calm wind, smooth air');
    expect(setWeatherAndWait).toHaveBeenCalledWith(spec.exerciseId, undefined);
    expect(setUpAndWait).not.toHaveBeenCalled();
    expect(startAttempt).not.toHaveBeenCalled();
    confirm.mockRestore();

    page.live.state.set({ ...CONNECTED, weather: { ok: true, note: 'Weather set: clear sky, calm wind, smooth air.' } });
    await page.settle();
    expect(page.texts('.go p')).toContain('Weather set: clear sky, calm wind, smooth air.');
  });

  it('offers the lesson’s own place only where a lesson names one, and asks X-Plane for the new flight only once the student confirms', async () => {
    const startAtPlaceAndWait = vi.fn(() => Promise.resolve());
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a1' }));
    expect((await show()).texts('button')).not.toContain('Start at the lesson’s airport');

    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    const placed = { ...spec, startPlace: { name: 'Somewhere Field (XXXX), on the east apron', latitudeDeg: 47.5, longitudeDeg: 9.5, headingDegTrue: 270 } };
    const page = await show({ startAtPlaceAndWait, startAttempt }, CONNECTED, placed);
    await page.click('Start at the lesson’s airport');
    expect(startAtPlaceAndWait).not.toHaveBeenCalled();
    await page.click('Start at the lesson’s airport');
    expect(confirm.mock.calls[1][0]).toContain('Somewhere Field (XXXX), on the east apron, cold and dark');
    expect(confirm.mock.calls[1][0]).toContain('ends the flight you have in X-Plane now');
    expect(startAtPlaceAndWait).toHaveBeenCalledWith(spec.exerciseId);
    expect(startAttempt).not.toHaveBeenCalled();
    confirm.mockRestore();

    page.live.state.set({ ...CONNECTED, startFlight: { ok: true, note: 'A new flight was started at Somewhere Field (XXXX), with the engine stopped.' } });
    await page.settle();
    expect(page.texts('.go p')).toContain('A new flight was started at Somewhere Field (XXXX), with the engine stopped.');
  });

  it('offers no weather for an exercise flown in the weather of the day', async () => {
    const page = await show({}, CONNECTED, { ...spec, weather: undefined });
    expect(page.texts('button')).not.toContain('Set the weather');
  });

  it('begins a lesson that fails systems only once the student has agreed to that', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a1' }));
    const failing = { ...spec, tasks: spec.tasks.map((t) => ({ ...t, failures: [{ systems: ['engine' as const], step: t.pattern.kind === 'sequence' ? t.pattern.steps[0].id : '' }] })) };
    const page = await show({ startAttempt }, CONNECTED, failing);
    expect(page.texts('.agree')[0]).toContain('fails a system of your aircraft, without warning');
    expect(page.element.querySelector<HTMLButtonElement>('.begin')?.disabled).toBe(true);

    page.element.querySelector<HTMLInputElement>('.agree input')!.click();
    await page.settle();
    await page.click('Begin exercise');
    expect(startAttempt).toHaveBeenCalledWith(spec.exerciseId, { autoEnd: false, partId: undefined, cues: true, level: 1, climb: true, allowFailures: true });
  });

  it('asks for that agreement in the lesson of ours that stops the engine, whichever part is chosen', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a1' }));
    const page = await show({ startAttempt }, { ...CONNECTED, onGround: true }, engineFailure);
    expect(page.texts('.agree')).toHaveLength(1);
    expect(page.element.querySelector<HTMLButtonElement>('.begin')?.disabled).toBe(true);
    // It starts on the runway, so being on the ground is no warning.
    expect(page.element.querySelector('.grounded')).toBeNull();

    // Landing ahead carries no caution. The turn back does, and it is in sight before that part begins.
    expect(page.element.querySelector('.caution')).toBeNull();
    page.element.querySelectorAll<HTMLButtonElement>('.part-choice button')[1].click();
    page.element.querySelector<HTMLInputElement>('.agree input')!.click();
    await page.settle();
    expect(page.texts('.caution')).toHaveLength(1);
    expect(page.texts('.caution')[0]).toContain('In a real aircraft, land ahead');
    await page.click('Begin exercise');
    expect(startAttempt).toHaveBeenCalledWith('engine-failure', { autoEnd: false, partId: 'turn-back', cues: true, level: 1, climb: true, allowFailures: true });
  });

  it('sets the weather of the part chosen when a part has its own, with the wind said from the runway', async () => {
    const setWeatherAndWait = vi.fn(() => Promise.resolve());
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const page = await show({ setWeatherAndWait }, CONNECTED, crosswind);
    await page.click('Set the weather');
    expect(confirm.mock.calls[0][0]).toContain('clear sky, wind straight across the runway from the left at 8 kts, smooth air');
    expect(setWeatherAndWait).toHaveBeenLastCalledWith('crosswind-landing', 'moderate');

    page.element.querySelectorAll<HTMLButtonElement>('.part-choice button')[3].click();
    await page.settle();
    await page.click('Set the weather');
    expect(confirm.mock.calls[1][0]).toContain('wind straight across the runway from the left at 15 kts, turbulence');
    expect(setWeatherAndWait).toHaveBeenLastCalledWith('crosswind-landing', 'rough');
    confirm.mockRestore();
  });

  it('places the aircraft for the part chosen when a part has its own place: the runway for a takeoff, final for a landing', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a1' }));
    const setUpAndWait = vi.fn(() => Promise.resolve());
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const page = await show({ startAttempt, setUpAndWait }, { ...CONNECTED, onGround: true }, shortField);
    // The takeoff starts on the runway: nothing to warn of on the ground.
    expect(page.element.querySelector('.grounded')).toBeNull();

    page.element.querySelectorAll<HTMLButtonElement>('.part-choice button')[1].click();
    await page.settle();
    expect(page.texts('.grounded')[0]).toContain('this exercise starts on final');
    await page.click('Reposition and begin');
    expect(setUpAndWait).toHaveBeenCalledWith('short-field', 'landing');
    expect(startAttempt).toHaveBeenCalledWith('short-field', { autoEnd: false, partId: 'landing', cues: true, level: 1, climb: true });
    confirm.mockRestore();
  });

  it('continues a recording at the part chosen after placing the aircraft for it, when asked to', async () => {
    const resumeAttempt = vi.fn(() => Promise.resolve({ id: 'a3' }));
    const setUpAndWait = vi.fn(() => Promise.resolve());
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(false).mockReturnValueOnce(true);
    const last = [{ id: 'a1', startedAt: '2026-11-01T10:00:00Z', score: 90, tries: 1, assessedPassed: false, passed: false, waivedCount: 0, syllabusVersion: 1, graderVersion: '13', partsPassed: ['takeoff'], partScores: { takeoff: 90 }, partsFlown: ['takeoff'], flightId: 'f1' }];
    const page = await show({ resumeAttempt, setUpAndWait, attempts: () => Promise.resolve(last) }, CONNECTED, shortField);
    await TestBed.inject(PartsProgressService).refresh(shortField);
    await page.settle();
    expect(page.texts('.also button')).toContain('Reposition and continue');

    await page.click('Reposition and continue');
    expect(setUpAndWait).not.toHaveBeenCalled();
    expect(resumeAttempt).not.toHaveBeenCalled();
    await page.click('Reposition and continue');
    expect(setUpAndWait).toHaveBeenCalledWith('short-field', 'landing');
    expect(resumeAttempt).toHaveBeenCalledWith('a1', { autoEnd: false, partId: 'landing', cues: true, climb: true });
    confirm.mockRestore();
  });

  it('during a recording sets the weather of the part being flown', async () => {
    const setWeatherAndWait = vi.fn(() => Promise.resolve());
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    const page = await show({ setWeatherAndWait }, CONNECTED, crosswind);
    page.live.state.set({ ...CONNECTED, attempt: recording({ courseId: EXTREME, exerciseId: 'crosswind-landing', partId: 'maximum' }) });
    await page.settle();
    await page.click('Set the weather');
    expect(confirm.mock.calls[0][0]).toContain('at 15 kts, smooth air');
    expect(setWeatherAndWait).toHaveBeenCalledWith('crosswind-landing', 'maximum');
    confirm.mockRestore();
  });

  it('asks for no agreement in a lesson that fails nothing', async () => {
    const page = await show();
    expect(page.element.querySelector('.agree')).toBeNull();
  });

  it('on the ground for an exercise flown in the air, says so and makes placing the aircraft the main button', async () => {
    const page = await show({}, { ...CONNECTED, onGround: true });
    expect(page.texts('.grounded')[0]).toContain('You are on the ground, and this exercise is flown in the air.');
    expect(page.texts('button.primary')).toEqual(['Reposition and begin']);
    expect(page.texts('.also button')).toEqual(['Begin exercise', 'Set the weather', 'Float the overlay']);

    page.live.state.set(CONNECTED);
    await page.settle();
    expect(page.element.querySelector('.grounded')).toBeNull();
    expect(page.texts('button.primary')).toEqual(['Begin exercise']);
  });

  it('gives no such warning for an exercise that starts on the runway', async () => {
    const takeoff = syllabus.exercises.find((e) => e.exerciseId === 'takeoff')!;
    const page = await show({}, { ...CONNECTED, onGround: true }, takeoff);
    expect(page.element.querySelector('.grounded')).toBeNull();
  });

  it('shows why a recording could not start', async () => {
    const page = await show({ startAttempt: () => Promise.reject(new Error('Another exercise is being recorded.')) });
    await page.click('Begin exercise');
    expect(page.texts('.problem')).toEqual(['Another exercise is being recorded.']);
  });

  it('lists the parts of an exercise flown in parts, begins at the one chosen, and offers to continue the last recording', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a2' }));
    const resumeAttempt = vi.fn(() => Promise.resolve({ id: 'a3' }));
    const last = [{ id: 'a1', startedAt: '2026-11-01T10:00:00Z', score: 90, tries: 1, assessedPassed: false, passed: false, waivedCount: 0, syllabusVersion: 1, graderVersion: '13', partsPassed: ['elevator'], partScores: { elevator: 90 }, partsFlown: ['elevator'], flightId: 'f1' }];
    const page = await show({ startAttempt, resumeAttempt, attempts: () => Promise.resolve(last) }, CONNECTED, controls);
    await TestBed.inject(PartsProgressService).refresh(controls);
    await page.settle();
    const rows = page.texts('.part-choice button');
    expect(rows).toHaveLength(controls.parts!.length);
    expect(rows[0]).toContain('✓ 90');
    expect(page.element.querySelector('.part-choice .on')?.textContent).toContain(controls.parts![1].title);
    expect(page.texts('button.primary')).toEqual(['Continue the recording']);

    page.element.querySelectorAll<HTMLButtonElement>('.part-choice button')[2].click();
    await page.settle();
    await page.click('Continue the recording');
    expect(resumeAttempt).toHaveBeenCalledWith('a1', { autoEnd: false, partId: controls.parts![2].id, cues: true, climb: true });
    await page.click('Begin exercise');
    expect(startAttempt).toHaveBeenCalledWith(controls.exerciseId, { autoEnd: false, partId: controls.parts![2].id, cues: true, level: 1, climb: true });
  });

  it('once the lesson is passed, offers every level open, also when the latest recording, a level up, was ended unpassed', async () => {
    const startAttempt = vi.fn(() => Promise.resolve({ id: 'a3' }));
    const resumeAttempt = vi.fn(() => Promise.resolve({ id: 'a4' }));
    const summary = { score: 90, tries: 1, assessedPassed: false, waivedCount: 0, syllabusVersion: 1, graderVersion: '15', partScores: {}, partsFlown: ['main'], flightId: 'f1' };
    const attempts = [
      { ...summary, id: 'a2', startedAt: '2026-11-02T10:00:00Z', passed: false, partsPassed: [], level: 2 },
      { ...summary, id: 'a1', startedAt: '2026-11-01T10:00:00Z', passed: true, assessedPassed: true, partsPassed: ['main'], level: 1 },
    ];
    const page = await show({ startAttempt, resumeAttempt, attempts: () => Promise.resolve(attempts) });
    await TestBed.inject(PartsProgressService).refresh(spec);
    await page.settle();
    expect(page.texts('.level-choice button')).toEqual(['1 · Passed', '2 · Steady']);
    expect(page.texts('button.primary')).toEqual(['Begin exercise']);
    // The next level up is chosen until the student picks another.
    await page.click('Begin exercise');
    expect(startAttempt).toHaveBeenLastCalledWith(spec.exerciseId, { autoEnd: false, partId: undefined, cues: true, level: 2, climb: true });
    await page.click('1 · Passed');
    await page.click('Begin exercise');
    expect(startAttempt).toHaveBeenLastCalledWith(spec.exerciseId, { autoEnd: false, partId: undefined, cues: true, level: 1, climb: true });
    await page.click('Continue the last recording at level 2');
    expect(resumeAttempt).toHaveBeenCalledWith('a2', { autoEnd: false, partId: 'main', cues: true, climb: true });
  });

  it('during a recording shows the step being flown and its buttons, and nothing of the start', async () => {
    const page = await show();
    page.live.state.set({ ...CONNECTED, attempt: recording() });
    await page.settle();
    expect(page.texts('.say')).toEqual([spec.tasks[0].guide[0].say]);
    expect(page.element.querySelector('app-step-targets')).not.toBeNull();
    expect(page.element.querySelector('.begin, .before, .part-choice')).toBeNull();
    expect(page.texts('button')).toEqual(['End and debrief', 'Another try', 'Reposition and fly again', 'Set the weather', 'Hide help', 'Cancel without a debrief', 'Float the overlay']);
  });

  it('shows and hides help in flight; without it only the call is in sight, and what the last try missed is not listed', async () => {
    const setHelp = vi.fn(() => Promise.resolve());
    const page = await show({ setHelp });
    const last = { partId: 'main', level: 1, passed: false, score: 41, missed: [{ task: 'Hold', label: 'Altitude held', expected: '±100 ft', actual: '160 ft off' }] };
    page.live.state.set({ ...CONNECTED, attempt: recording({ help: false, tryNumber: 2, last }) });
    await page.settle();
    expect(page.texts('.say')).toEqual([spec.tasks[0].guide[0].say]);
    expect(page.element.querySelectorAll('app-step-targets li').length).toBe(0);
    expect(page.texts('.upcoming')).toEqual([]);
    expect(page.element.querySelector('.missed')).toBeNull();
    expect(page.element.querySelector('.last.failed')?.textContent).toContain('✗ not passed · 41');
    await page.click('Show help');
    expect(setHelp).toHaveBeenCalledWith('a1', true);
    page.live.state.set({ ...CONNECTED, attempt: recording({ help: true, tryNumber: 2, last }) });
    await page.settle();
    expect(page.element.querySelectorAll('app-step-targets li').length).toBeGreaterThan(0);
    expect(page.element.querySelector('.missed')).not.toBeNull();
    expect(page.texts('button')).toContain('Hide help');
  });

  it('at level 5 offers no help to show', async () => {
    const page = await show();
    page.live.state.set({ ...CONNECTED, attempt: recording({ level: 5, help: false }) });
    await page.settle();
    expect(page.texts('button')).not.toContain('Show help');
    expect(page.texts('button')).not.toContain('Hide help');
    expect(page.element.querySelectorAll('app-step-targets li').length).toBe(0);
  });

  it('says before the first solo that it is flown without help', async () => {
    const solo = syllabus.exercises.find((e) => e.exerciseId === 'solo-check')!;
    const page = await show({}, CONNECTED, solo);
    expect(page.text()).toContain('Flown without help');
  });

  it('once the opening is held, pauses before the first call: nothing to press, its targets in sight, the call to come next', async () => {
    const page = await show();
    const grade = {
      passed: false,
      score: 0,
      tasks: [
        { taskId: 'establish', status: 'complete', milestones: ['level'], checks: [] },
        { taskId: 'main', status: 'not-performed', milestones: [], checks: [], startsInS: 3.2 },
      ],
    };
    const guide = [{ taskId: 'establish', current: 1, complete: true }, { taskId: 'main', current: -1, complete: false }];
    page.live.state.set({ ...CONNECTED, attempt: recording({ grade: grade as unknown as LiveAttempt['grade'], guide }) });
    await page.settle();
    expect(page.texts('.say')).toEqual(['Established. Hold it there.']);
    expect(page.texts('.place')[0]).toContain('Starting in 4 s');
    expect(page.texts('.upcoming')).toEqual([`Next: ${spec.tasks[1].guide[0].say}`]);
    expect(page.element.querySelector('app-step-targets')).not.toBeNull();
    expect(page.texts('button')).not.toContain('Done, next');
  });

  it('skips the step being flown, starts another try, and ends the recording', async () => {
    const skipStep = vi.fn(() => Promise.resolve());
    const newTry = vi.fn(() => Promise.resolve());
    const finishAttempt = vi.fn(() => Promise.resolve());
    const page = await show({ skipStep, newTry, finishAttempt });
    // The shared opening task is done, and the hold of the task after it is being flown.
    const done = { taskId: spec.tasks[0].id, status: 'complete', passed: true, score: 100, milestones: ['level'], refs: [], marks: [], checks: [] };
    const grade = { tasks: [done, { taskId: spec.tasks[1].id, status: 'unfinished', passed: false, score: 0, milestones: [], refs: [], marks: [], checks: [] }] };
    page.live.state.set({ ...CONNECTED, attempt: recording({ grade: grade as unknown as LiveAttempt['grade'] }) });
    await page.settle();
    // Skip step is switched off for now (SHOW_SKIP_STEP).
    expect(page.texts('button')).not.toContain('Skip step');
    expect(skipStep).not.toHaveBeenCalled();
    await page.click('Another try');
    expect(newTry).toHaveBeenCalledWith('a1', undefined);
    await page.click('End and debrief');
    expect(finishAttempt).toHaveBeenCalledWith('a1');
  });

  it('says how the try before ended while the next is flown, and the level it climbed to', async () => {
    const page = await show({}, CONNECTED, controls);
    const parts = [{ partId: 'elevator', passed: false, score: 95, tries: 1, bestLevel: 1 }, { partId: 'ailerons', passed: false, tries: 1, bestLevel: 0 }];
    page.live.state.set({ ...CONNECTED, attempt: recording({ exerciseId: controls.exerciseId, partId: 'elevator', level: 2, tryNumber: 2, last: { partId: 'ailerons', level: 1, passed: true, score: 88, missed: [] }, parts: parts as LiveAttempt['parts'] }) });
    await page.settle();
    expect(page.text()).toContain('Last try: Part 2, ✓ passed · 88 · Now level 2');
    expect(page.element.querySelector('app-level-badge')?.textContent).toContain('Optional · Level 2 · Steady');
    expect(page.text()).toContain('The lesson is passed. Press End and debrief to move on to the next lesson. Staying is optional: a pass at these tighter limits counts for level 2, Steady.');
    expect(page.texts('button')).not.toContain('Grade me');
    page.live.state.set({ ...CONNECTED, attempt: recording({ exerciseId: controls.exerciseId, partId: 'ailerons', last: { partId: 'ailerons', level: 1, passed: false, score: 41, missed: [{ task: 'Bank', label: 'Bank held', expected: '±5°', actual: '9° off' }] }, parts: parts as LiveAttempt['parts'] }) });
    await page.settle();
    expect(page.element.querySelector('.last.failed')?.textContent).toContain('✗ not passed · 41');
    expect(page.element.querySelector('.missed')?.textContent).toMatch(/Bank held\s*9° off\s*standard ±5°/);
    // At level 1, the lesson as written, there is no badge.
    expect(page.element.querySelector('app-level-badge')).toBeNull();
  });

  it('in an exercise flown in parts, shows how each part stands and goes to any of them', async () => {
    const newTry = vi.fn(() => Promise.resolve());
    const page = await show({ newTry }, CONNECTED, controls);
    const parts = [{ partId: 'elevator', passed: true, score: 95 }, { partId: 'ailerons', passed: false, score: 10 }];
    page.live.state.set({ ...CONNECTED, attempt: recording({ exerciseId: controls.exerciseId, partId: 'ailerons', parts: parts as LiveAttempt['parts'] }) });
    await page.settle();
    expect(page.texts('.part-list .status')).toEqual(['✓', '', '', '', '']);
    expect(page.texts('.part-list li.here')[0]).toContain(controls.parts![1].title);
    // The way on is a button only once the part being flown is passed: until then the list is the way to switch.
    expect(page.text()).not.toContain('Next part');
    page.live.state.set({ ...CONNECTED, attempt: recording({ exerciseId: controls.exerciseId, partId: 'ailerons', done: true, grade: { passed: true, score: 90, tasks: [] } as unknown as LiveAttempt['grade'], parts: [parts[0], { partId: 'ailerons', passed: true, score: 90 }] as LiveAttempt['parts'] }) });
    await page.settle();
    await page.click(`Next part: ${controls.parts![2].title}`);
    expect(newTry).toHaveBeenCalledWith('a1', controls.parts![2].id);
    expect(page.texts('button')).not.toContain('Restart this part');
    // Done and not passed: flying it again is the way on.
    page.live.state.set({ ...CONNECTED, attempt: recording({ exerciseId: controls.exerciseId, partId: 'ailerons', done: true, grade: { passed: false, score: 40, tasks: [] } as unknown as LiveAttempt['grade'], parts: parts as LiveAttempt['parts'] }) });
    await page.settle();
    expect(page.text()).not.toContain('Next part');
    await page.click('Restart this part');
    expect(newTry).toHaveBeenLastCalledWith('a1', undefined);
    await page.click('Fly it');
    expect(newTry).toHaveBeenCalledWith('a1', controls.parts![0].id);
    expect(page.element.querySelector('.stop.ready')).toBeNull();
    page.live.state.set({ ...CONNECTED, attempt: recording({ exerciseId: controls.exerciseId, partId: 'ailerons', passedLevel: 1, parts: controls.parts!.map((p) => ({ partId: p.id, passed: true, score: 90, bestLevel: 1 })) as LiveAttempt['parts'] }) });
    await page.settle();
    expect(page.element.querySelector('.stop.ready')).not.toBeNull();
    expect(page.text()).not.toContain('Fly this part again');
    await page.click('Restart');
    expect(newTry).toHaveBeenCalledWith('a1', undefined);
  });

  it('opens the debrief when the recording it was following ends', async () => {
    const page = await show();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    page.live.state.set({ ...CONNECTED, attempt: recording() });
    await page.settle();
    expect(navigate).not.toHaveBeenCalled();
    page.live.state.set(CONNECTED);
    await page.settle();
    expect(navigate).toHaveBeenCalledWith(['/attempts', 'a1']);
  });

  it('cancels a recording once the student confirms, and opens no debrief', async () => {
    const discardAttempt = vi.fn(() => Promise.resolve());
    const page = await show({ discardAttempt });
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    page.live.state.set({ ...CONNECTED, attempt: recording() });
    await page.settle();

    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await page.click('Cancel without a debrief');
    expect(discardAttempt).not.toHaveBeenCalled();

    confirm.mockReturnValue(true);
    await page.click('Cancel without a debrief');
    expect(discardAttempt).toHaveBeenCalledWith('a1');
    page.live.state.set(CONNECTED);
    await page.settle();
    expect(navigate).not.toHaveBeenCalled();
    expect(page.element.querySelector('.begin')).not.toBeNull();
    confirm.mockRestore();
  });

  it('leaves a recording of another exercise alone', async () => {
    const page = await show();
    page.live.state.set({ ...CONNECTED, attempt: recording({ exerciseId: 'climb' }) });
    await page.settle();
    expect(page.element.querySelector('.begin')).not.toBeNull();
    expect(page.element.querySelector('.say')).toBeNull();
  });

  it('says when everything is done, and when the recording will end by itself', async () => {
    const page = await show();
    page.live.state.set({ ...CONNECTED, attempt: recording({ done: true, autoEnd: true, autoEndInS: 14.2, tryNumber: 2, passedLevel: 1 }) });
    await page.settle();
    expect(page.texts('.place')[0]).toBe('All done · Try 2');
    expect(page.text()).toContain('Ending automatically in 14 s.');
    expect(page.element.querySelector('.stop.ready')).not.toBeNull();
    page.live.state.set({ ...CONNECTED, attempt: recording() });
    await page.settle();
    expect(page.element.querySelector('.stop.ready')).toBeNull();
  });

  it('says what went wrong when the school could not set the aircraft up', async () => {
    const page = await show({}, { ...CONNECTED, setUp: { ok: false, note: 'The engine is still off.' } as LiveState['setUp'] });
    expect(page.texts('.problem')).toEqual(['The engine is still off.']);
  });

  it('only watches while another device has the controls', async () => {
    const page = await show({}, { ...CONNECTED, control: { held: true, mine: false, holderName: 'an Android tablet' } });
    expect(page.element.querySelector<HTMLButtonElement>('.begin')!.disabled).toBe(true);
    expect(page.text()).toContain('Read-only: the controls are with an Android tablet.');

    page.live.state.set({ ...CONNECTED, control: { held: true, mine: true, holderName: 'a Linux computer' } });
    await page.settle();
    expect(page.element.querySelector<HTMLButtonElement>('.begin')!.disabled).toBe(false);
  });
});
