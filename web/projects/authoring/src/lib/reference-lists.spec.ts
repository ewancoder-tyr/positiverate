import { referencesOf } from './reference-lists';
import { Json } from './shape-values';

describe('what a file can name', () => {
  it('is gathered from the course and from the exercise being edited', () => {
    const files = [
      { path: 'lessons/takeoff.json', kind: 'lessons/*.json' },
      { path: 'lessons/landing.json', kind: 'lessons/*.json' },
      { path: 'exams/stage-01.json', kind: 'exams/*.json' },
      { path: 'manifest.json', kind: 'manifest.json' },
    ];
    const exercise: Json = {
      tasks: [
        { id: 'climb', pattern: { kind: 'sequence', steps: [{ id: 'rotate' }, { id: 'vy' }] } },
        { id: 'stall', pattern: { kind: 'hold' } },
        { id: 'level', pattern: { kind: 'sequence', steps: [{ id: 'vy' }] } },
      ],
    };

    expect(referencesOf(files, { level: {}, 'slow-clean': {} }, [{ id: 'vy', value: 75 }, { id: 'vfe', value: 85 }], exercise)).toEqual({
      lesson: ['takeoff', 'landing'],
      exam: ['stage-01'],
      entry: ['level', 'slow-clean'],
      variable: ['$vy', '$vfe'],
      task: ['climb', 'stall', 'level'],
      step: ['rotate', 'vy'],
    });
  });

  it('is empty for a course that has none of it', () => {
    expect(referencesOf([], undefined, undefined, [1, 2])).toEqual({ lesson: [], exam: [], entry: [], variable: [], task: [], step: [] });
  });
});
