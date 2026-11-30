import { AppliedPreset, stepTasks, withPreset } from './preset-step';
import { Json } from './shape-values';

const EXERCISE: Json = {
  exerciseId: 'climb',
  tasks: [
    {
      id: 'climb',
      title: 'Climb',
      guide: [{ after: 'start', say: 'Full power.' }],
      pattern: { kind: 'sequence', steps: [{ id: 'power', text: 'Full power.' }] },
      checks: [{ id: 'ball', type: 'maxAbs' }],
    },
    { id: 'stall', title: '', pattern: { kind: 'hold' }, checks: [] },
  ],
};
const MADE: AppliedPreset = { step: { id: 'vy', text: 'Hold seventy five knots.' }, checks: [{ id: 'vy-check', type: 'band', step: 'vy' }] };

describe('a step made by a preset', () => {
  it('goes after the task’s steps, with its check and its line, and touches nothing else', () => {
    const changed = withPreset(EXERCISE, 'climb', MADE) as { exerciseId: string; tasks: { id: string; guide: unknown[]; pattern: { steps: { id: string }[] }; checks: { id: string }[] }[] };

    expect(changed.tasks[0].pattern.steps.map((s) => s.id)).toEqual(['power', 'vy']);
    expect(changed.tasks[0].checks.map((c) => c.id)).toEqual(['ball', 'vy-check']);
    expect(changed.tasks[0].guide).toEqual([{ after: 'start', say: 'Full power.' }, { after: 'power', say: 'Hold seventy five knots.' }]);
    expect(changed.tasks[1]).toBe((EXERCISE as { tasks: unknown[] }).tasks[1]);
    expect(changed.exerciseId).toBe('climb');
    // The exercise it was made from is as it was.
    expect((EXERCISE as { tasks: { pattern: { steps: unknown[] } }[] }).tasks[0].pattern.steps).toHaveLength(1);
  });

  it('is the first step of a task that has none, called at the start', () => {
    const empty: Json = { tasks: [{ id: 'one', pattern: { kind: 'sequence', steps: [] } }] };
    const changed = withPreset(empty, 'one', MADE) as { tasks: { guide: unknown[]; checks: unknown[] }[] };

    expect(changed.tasks[0].guide).toEqual([{ after: 'start', say: 'Hold seventy five knots.' }]);
    expect(changed.tasks[0].checks).toHaveLength(1);
  });

  it('is refused where an id is taken, by a step or by a check, and where the task is not flown in steps', () => {
    expect(() => withPreset(EXERCISE, 'climb', { ...MADE, step: { id: 'power' } })).toThrow(/'power'/);
    expect(() => withPreset(EXERCISE, 'climb', { ...MADE, step: { id: 'ball' } })).toThrow(/'ball'/);
    expect(() => withPreset(EXERCISE, 'climb', { ...MADE, checks: [{ id: 'power' }] })).toThrow(/'power'/);
    expect(() => withPreset(EXERCISE, 'nothing', MADE)).toThrow(/no task/);
  });

  it('is offered only for tasks flown step by step', () => {
    expect(stepTasks(EXERCISE)).toEqual([{ id: 'climb', title: 'Climb', last: 'power' }]);
    expect(stepTasks({ tasks: [{ id: 'one', pattern: { kind: 'sequence', steps: [] } }] })).toEqual([{ id: 'one', title: 'one' }]);
    expect(stepTasks({ tasks: 'none' })).toEqual([]);
    expect(stepTasks(undefined)).toEqual([]);
  });
});
