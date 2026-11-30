import { newLineAt, paintJson } from './json-paint';

describe('JSON colored for the editor', () => {
  it('tells names, texts, numbers, and words apart and loses nothing', () => {
    const text = '{\n  "id": "hold",\n  "limit": -1.5,\n  "angle": true\n}';
    const tokens = paintJson(text);
    expect(tokens.map((t) => t.text).join('')).toBe(text);
    expect(tokens.filter((t) => t.kind !== 'plain').map((t) => `${t.kind} ${t.text}`)).toEqual(['key "id"', 'string "hold"', 'key "limit"', 'number -1.5', 'key "angle"', 'word true']);
  });

  it('keeps text that is not JSON yet', () => {
    const text = '{ "say": "an open text\n  nonsense: tru';
    expect(paintJson(text).map((t) => t.text).join('')).toBe(text);
  });

  it('sets a new line in', () => {
    expect(newLineAt('{\n  "a": 1,', 11)).toBe('\n  ');
    expect(newLineAt('{\n  "a": {', 10)).toBe('\n    ');
  });
});
