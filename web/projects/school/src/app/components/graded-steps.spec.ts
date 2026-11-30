import { TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { LiveAttempt, LiveState } from '../api.service';
import { stepsOf } from '../syllabus.service';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { NAVIGATION } from '../testing/syllabus-files.spec-helper';
import { PartsProgressService } from '../parts-progress.service';
import { GradedSteps } from './graded-steps';

// An exercise flown on the ground, step by step, each step with its targets: one of C172 PPL: Visual navigation.
const syllabus = realSyllabus(NAVIGATION);
const firstSolo = realSyllabus();
const spec = syllabus.exercises.find((e) => e.exerciseId === 'shutdown')!;
const task = spec.tasks[0];
const steps = stepsOf(task)!;

function flying(current: number, progress?: object): LiveState {
  const grade = { tasks: [{ taskId: task.id, status: 'unfinished', passed: false, score: 0, milestones: steps.slice(0, current).map((s) => s.id), refs: [], marks: [], checks: [], current: progress }] };
  const attempt = { id: 'a1', courseId: NAVIGATION, exerciseId: spec.exerciseId, elapsedS: 20, tryNumber: 1, done: false, autoEnd: false, partId: 'main', parts: [], grade, guide: [{ taskId: task.id, current, complete: false }] };
  return { connected: true, attempt: attempt as unknown as LiveAttempt };
}

describe('GradedSteps', () => {
  it('lists every step alike with all its targets, also during a recording', async () => {
    const page = await showPage(GradedSteps, { syllabus, inputs: { spec } });
    const all = () => [...page.element.querySelectorAll('.graded-list > li:not(.phase-heading)')];
    expect(all()).toHaveLength(task.guide.length);
    expect(all()[0].textContent).toContain(steps[0].text);
    expect(all()[0].querySelector('.hold-text')?.textContent).toContain(`held for ${steps[0].holdSeconds} s`);
    page.live.state.set(flying(1));
    await page.settle();
    expect(all().map((r) => r.querySelector('.tick')?.textContent)).toEqual(task.guide.map((_, i) => String(i + 1)));
    expect(all().map((r) => r.querySelectorAll('.goals li').length)).toEqual(steps.map((s) => s.conditions.length));
    expect(page.element.querySelector('.goals.live')).toBeNull();
  });

  it('has a listen button beside every step, for hearing its line', async () => {
    const page = await showPage(GradedSteps, { syllabus, inputs: { spec } });
    expect(page.element.querySelectorAll('.graded-list app-listen-line button').length).toBe(task.guide.length);
  });

  it('opens with the shared straight-and-level task', async () => {
    const level = firstSolo.exercises.find((e) => e.exerciseId === 'straight-level')!;
    const page = await showPage(GradedSteps, { syllabus: firstSolo, inputs: { spec: level } });
    expect(page.texts('h3')[0]).toBe('Establish straight-and-level flight');
    expect(page.element.querySelectorAll('.opening')).toHaveLength(1);
    expect(page.texts('.opening')[0]).toContain('not graded');
    const first = page.element.querySelector('.graded-list > li')!;
    expect(first.querySelectorAll('.goals li')).toHaveLength(5);
  });

  it('shows an exercise flown in parts one part at a time behind tabs, each beginning with its own opening, and ticks the parts of the recording that can be continued', async () => {
    const controls = firstSolo.exercises.find((e) => e.exerciseId === 'controls')!;
    const last = [{ id: 'a1', startedAt: '2026-11-01T10:00:00Z', score: 90, tries: 1, assessedPassed: false, passed: false, waivedCount: 0, syllabusVersion: 1, graderVersion: '13', partsPassed: ['ailerons'], partScores: { ailerons: 90 }, partsFlown: ['ailerons'], flightId: 'f1' }];
    const page = await showPage(GradedSteps, { syllabus: firstSolo, inputs: { spec: controls }, api: { attempts: () => Promise.resolve(last) } });
    await TestBed.inject(PartsProgressService).refresh(controls);
    await page.settle();
    const tabs = [...page.element.querySelectorAll<HTMLButtonElement>('.part-tab')];
    expect(tabs).toHaveLength(controls.parts!.length);
    expect(tabs[0].textContent).toContain('1');
    expect(tabs[0].textContent).toContain(controls.parts![0].title);
    expect(tabs.map((t) => t.textContent.includes('✓'))).toEqual([false, true, false, false, false]);
    expect(tabs.map((t) => t.classList.contains('open'))).toEqual([true, false, false, false, false]);
    expect(page.element.querySelectorAll('.opening')).toHaveLength(1);
    const stepsOfFirst = page.element.querySelectorAll('.graded-list > li').length;

    tabs[2].click();
    await page.settle();
    expect(tabs.map((t) => t.getAttribute('aria-selected'))).toEqual(['false', 'false', 'true', 'false', 'false']);
    expect(page.element.querySelectorAll('.opening')).toHaveLength(1);
    const rudder = controls.tasks.filter((t) => controls.parts![2].tasks.includes(t.id));
    expect(page.element.querySelectorAll('.graded-list > li:not(.phase-heading)')).toHaveLength(rudder.reduce((n, t) => n + t.guide.length, 0));
    expect(stepsOfFirst).toBeGreaterThan(0);
    // The short theory of each part is read on the debrief, not here.
    expect(page.element.querySelector('.part-brief')).toBeNull();
  });
});
