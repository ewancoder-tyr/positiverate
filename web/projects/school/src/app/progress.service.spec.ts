import { TestBed } from '@angular/core/testing';
import { beforeEach, describe, expect, it } from 'vitest';
import { ApiService } from './api.service';
import { LiveService } from './live.service';
import { ProgressService } from './progress.service';
import { Exercise, SyllabusService } from './syllabus.service';
import { FakeLive, studentServer } from './testing/page.spec-helper';
import { madeUpCourse } from './testing/syllabus-files.spec-helper';

const settle = () => new Promise((resolve) => setTimeout(resolve));

describe('ProgressService', () => {
  let EXERCISES: Exercise[];
  let server: ReturnType<typeof studentServer>;
  let live: FakeLive;

  /** A device of the student's: its own page, the same server. */
  async function device(): Promise<ProgressService> {
    TestBed.resetTestingModule();
    live = new FakeLive();
    TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: Object.assign(new ApiService(), server) }, { provide: LiveService, useValue: live }] });
    TestBed.inject(SyllabusService).use(madeUpCourse([4, 4]));
    EXERCISES = TestBed.inject(SyllabusService).exercises;
    const progress = TestBed.inject(ProgressService);
    await progress.load();
    return progress;
  }

  beforeEach(() => {
    localStorage.clear();
    server = studentServer();
  });

  it('marks and unmarks an exercise', async () => {
    const progress = await device();
    progress.toggle(EXERCISES[0].id);
    expect(progress.isDone(EXERCISES[0].id)).toBe(true);
    expect(progress.doneCount()).toBe(1);
    progress.toggle(EXERCISES[0].id);
    expect(progress.isDone(EXERCISES[0].id)).toBe(false);
    expect(progress.doneCount()).toBe(0);
  });

  it('moves next-up past finished exercises', async () => {
    const progress = await device();
    expect(progress.nextUp()?.id).toBe(EXERCISES[0].id);
    progress.toggle(EXERCISES[0].id);
    expect(progress.nextUp()?.id).toBe(EXERCISES[1].id);
  });

  it('locks exercises by default, opening them one at a time', async () => {
    const progress = await device();
    const [first, second, third] = EXERCISES;
    expect(progress.isLocked(first.id)).toBe(false);
    expect(progress.isLocked(second.id)).toBe(true);
    progress.toggle(first.id);
    expect(progress.isLocked(second.id)).toBe(false);
    expect(progress.isLocked(third.id)).toBe(true);
  });

  it('keeps finished exercises open', async () => {
    const progress = await device();
    progress.toggle(EXERCISES[5].id);
    expect(progress.isLocked(EXERCISES[5].id)).toBe(false);
  });

  it('keeps progress and preferences on the server, so another device has them', async () => {
    const desktop = await device();
    desktop.toggle(EXERCISES[0].id);
    desktop.setLockStages(false);
    desktop.markWelcomed();
    desktop.setAutoEnd(true);
    await settle();

    const tablet = await device();
    expect(tablet.isDone(EXERCISES[0].id)).toBe(true);
    expect(tablet.lockStages()).toBe(false);
    expect(tablet.isLocked(EXERCISES[5].id)).toBe(false);
    expect(tablet.welcomed()).toBe(true);
    expect(tablet.autoEnd()).toBe(true);
  });

  it('follows a change made on another device', async () => {
    const tablet = await device();
    live.state.set({ connected: false, studentVersion: 1 });
    TestBed.tick();
    await server.setLessonDone(EXERCISES[0].id, true);
    expect(tablet.isDone(EXERCISES[0].id)).toBe(false);

    live.state.set({ connected: false, studentVersion: 2 });
    TestBed.tick();
    await settle();
    expect(tablet.isDone(EXERCISES[0].id)).toBe(true);
  });

  it('goes back to what the server holds when a change is refused, and says why', async () => {
    const refused = () => Promise.reject(new Error('This device is read-only: the controls are with a Linux computer.'));
    server.setLessonDone = refused;
    const progress = await device();
    progress.toggle(EXERCISES[0].id);
    await settle();
    expect(progress.isDone(EXERCISES[0].id)).toBe(false);
    expect(progress.problem()).toContain('read-only');
  });

  it('leaves a passed lesson for the device in control to mark', async () => {
    const progress = await device();
    live.state.set({ connected: false, control: { held: true, mine: false, holderName: 'an iPad' } });
    progress.markDone(EXERCISES[0].id);
    expect(progress.isDone(EXERCISES[0].id)).toBe(false);
  });
});
