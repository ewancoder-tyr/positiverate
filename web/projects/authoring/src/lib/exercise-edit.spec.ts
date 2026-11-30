import { checksAt, freeId, moveStep, removeStep, saidAt, setSaid, setStep, stepsOf } from './exercise-edit';
import { JsonObject } from './shape-values';

const task: JsonObject = {
  id: 'main',
  guide: [
    { after: 'start', say: 'Climb.' },
    { after: 'climb', say: 'Level off, now.' },
    { after: 'level', say: 'Well done.' },
  ],
  pattern: { kind: 'sequence', steps: [{ id: 'climb', text: 'Climb.' }, { id: 'level', text: 'Level off.' }] },
  checks: [{ id: 'speed', step: 'climb' }, { id: 'height', fromStep: 'level' }, { id: 'whole' }],
  failures: [{ step: 'level', systems: ['engine'] }],
};

const ids = (t: JsonObject) => stepsOf(t).map((s) => s['id']);
const guide = (t: JsonObject) => (t['guide'] as JsonObject[]).map((g) => `${g['after']}: ${g['say']}`);

describe('a task edited step by step', () => {
  it('reads what the instructor says for each step', () => {
    expect([saidAt(task, 0), saidAt(task, 1)]).toEqual(['Climb.', 'Level off, now.']);
    expect(checksAt(task, 'climb').map((c) => c['id'])).toEqual(['speed']);
  });

  it('lets the line follow the text only while they were the same', () => {
    expect(saidAt(setStep(task, 0, { id: 'climb', text: 'Climb at 75.' }), 0)).toBe('Climb at 75.');
    expect(saidAt(setStep(task, 1, { id: 'level', text: 'Level.' }), 1)).toBe('Level off, now.');
  });

  it('renames a step with everything that names it', () => {
    const renamed = setStep(task, 1, { id: 'cruise', text: 'Level off.' });
    expect(ids(renamed)).toEqual(['climb', 'cruise']);
    expect(guide(renamed)).toEqual(['start: Climb.', 'climb: Level off, now.', 'cruise: Well done.']);
    expect((renamed['checks'] as JsonObject[])[1]['fromStep']).toBe('cruise');
    expect((renamed['failures'] as JsonObject[])[0]['step']).toBe('cruise');
  });

  it('makes, changes, and removes a line', () => {
    expect(saidAt(setSaid(task, 0, 'Full power, climb.'), 0)).toBe('Full power, climb.');
    expect(guide(setSaid(task, 1, ''))).toEqual(['start: Climb.', 'level: Well done.']);
    const silent: JsonObject = { ...task, guide: [] };
    expect(guide(setSaid(silent, 1, 'Level.'))).toEqual(['climb: Level.']);
  });

  it('moves a step with its line', () => {
    const moved = moveStep(task, 1, -1);
    expect(ids(moved)).toEqual(['level', 'climb']);
    expect(guide(moved)).toEqual(['start: Level off, now.', 'level: Climb.', 'level: Well done.']);
    expect(moveStep(task, 0, -1)).toBe(task);
  });

  it('removes a step with its line and its checks', () => {
    const removed = removeStep(task, 0);
    expect(ids(removed)).toEqual(['level']);
    expect(guide(removed)).toEqual(['start: Level off, now.', 'level: Well done.']);
    expect((removed['checks'] as JsonObject[]).map((c) => c['id'])).toEqual(['height', 'whole']);
  });

  it('keeps the line of an announced step at its announcement', () => {
    const called: JsonObject = {
      guide: [{ after: 'start', say: 'Climb.' }, { after: 'ann:level', say: 'Level off.' }],
      pattern: { kind: 'sequence', steps: [{ id: 'climb' }, { id: 'level', announce: [{ field: 'altitudeFtMsl', op: '>=', value: 3000 }] }] },
      checks: [],
    };
    expect(saidAt(called, 1)).toBe('Level off.');
    expect(guide(setStep(called, 1, { id: 'cruise', announce: [] }))).toEqual(['start: Climb.', 'ann:cruise: Level off.']);
    expect(guide(moveStep(called, 1, -1))).toEqual(['ann:level: Level off.', 'level: Climb.']);
    expect(guide(removeStep(called, 0))).toEqual(['ann:level: Level off.']);
    expect(guide(setSaid({ ...called, guide: [] }, 1, 'Now.'))).toEqual(['ann:level: Now.']);
  });

  it('finds an id that is free', () => {
    expect([freeId(task, 'hold'), freeId(task, 'climb'), freeId(task, 'speed')]).toEqual(['hold', 'climb-2', 'speed-2']);
  });
});
