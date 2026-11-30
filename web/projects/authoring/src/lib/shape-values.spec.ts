import { ShapeInfo } from './contracts';
import { FormContext, asKind, inside, labelOf, numberOf, parametersOf, startOf, summaryOf } from './shape-values';

const SHAPES: ShapeInfo[] = [
  {
    name: 'CourseStage',
    parameters: [
      { name: 'number', type: 'number', required: true },
      { name: 'title', type: 'text', required: true },
      { name: 'sections', type: 'list', required: true, of: 'CourseSection' },
      { name: 'note', type: 'text', required: false },
    ],
  },
];

const CONTEXT: FormContext = {
  shapes: SHAPES,
  kinds: {
    check: [],
    pattern: [],
    condition: [
      { name: 'near', summary: 'Within a tolerance of a value.', parameters: [
        { name: 'field', type: 'field', required: true },
        { name: 'value', type: 'number', required: true },
        { name: 'tol', type: 'number', required: true },
      ] },
      { name: '>=', summary: 'At or above a value.', parameters: [
        { name: 'field', type: 'field', required: true },
        { name: 'value', type: 'number', required: true },
      ] },
    ],
  },
  fields: [],
};

describe('a value of a course file', () => {
  it('says what a list or a map holds', () => {
    expect(inside({ type: 'list', of: 'text' })).toEqual({ type: 'text', choices: undefined, refers: undefined });
    expect(inside({ type: 'list', of: 'text', refers: 'lesson' }).refers).toBe('lesson');
    expect(inside({ type: 'list', of: 'CourseStage' })).toEqual({ type: 'object', of: 'CourseStage' });
    expect(inside({ type: 'map', of: 'list of text' })).toEqual({ type: 'list', of: 'text', choices: undefined, refers: undefined });
    expect(inside({ type: 'list', of: 'text', choices: ['engine'] }).choices).toEqual(['engine']);
    expect(inside({ type: 'list', of: 'condition' }).type).toBe('condition');
  });

  it('starts with what must be written and nothing else', () => {
    expect(startOf({ type: 'object', of: 'CourseStage' }, CONTEXT)).toEqual({ number: 0, title: '', sections: [] });
    expect(startOf({ type: 'text', choices: ['ground', 'study'] }, CONTEXT)).toBe('ground');
    expect(startOf({ type: 'map', of: 'text' }, CONTEXT)).toEqual({});
    expect(startOf({ type: 'flag' }, CONTEXT)).toBe(false);
  });

  it('starts a condition as the first kind, and makes one kind into another', () => {
    expect(startOf({ type: 'condition' }, CONTEXT)).toEqual({ op: 'near', field: '', value: 0, tol: 0 });
    // What the new kind can also hold is kept, the rest is lost, and what it must have is given a start.
    expect(asKind('condition', '>=', { op: 'near', field: 'airspeedKt', value: 75, tol: 5 }, CONTEXT)).toEqual({ op: '>=', field: 'airspeedKt', value: 75 });
    expect(asKind('condition', 'near', { op: '>=', field: 'airspeedKt', value: 75 }, CONTEXT)).toEqual({ op: 'near', tol: 0, field: 'airspeedKt', value: 75 });
    expect(parametersOf({ type: 'condition' }, { op: '>=' }, CONTEXT).map((p) => p.name)).toEqual(['field', 'value']);
    expect(parametersOf({ type: 'condition' }, { op: 'unheard-of' }, CONTEXT)).toEqual([]);
    expect(summaryOf({ field: 'airspeedKt', op: 'near', value: 75, tol: 5 }, 0)).toBe('airspeedKt near 75');
  });

  it('reads a number, a variable, or keeps what was typed', () => {
    expect(numberOf(' 75 ')).toBe(75);
    expect(numberOf('-0.05')).toBe(-0.05);
    expect(numberOf('$vy')).toBe('$vy');
    expect(numberOf('seventy')).toBe('seventy');
    expect(numberOf('')).toBeNull();
  });

  it('labels a property and names a thing in a list', () => {
    expect(labelOf('holdSeconds')).toBe('Hold seconds');
    expect(labelOf('windFromRunwayDeg')).toBe('Wind from runway deg');
    expect(summaryOf({ id: 'takeoff', title: 'Short-field takeoff' }, 0)).toBe('Short-field takeoff');
    expect(summaryOf({ number: 3, sections: [] }, 2)).toBe('Number 3');
    expect(summaryOf('a line', 4)).toBe('5');
  });
});
