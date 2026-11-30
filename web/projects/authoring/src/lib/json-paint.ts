export interface JsonToken {
  readonly text: string;
  readonly kind: 'key' | 'string' | 'number' | 'word' | 'plain';
}

const TOKEN = /("(?:\\.|[^"\\\n])*"?)(?=(\s*:)?)|(-?\d+(?:\.\d+)?(?:[eE][+-]?\d+)?)|\b(true|false|null)\b|([^"\-\dtfn]+|.)/gs;

/** Text that is not JSON yet is cut as far as it makes sense, and nothing of it is lost. */
export function paintJson(text: string): JsonToken[] {
  const tokens: JsonToken[] = [];
  for (const match of text.matchAll(TOKEN)) {
    const kind = match[1] !== undefined ? (match[2] !== undefined ? 'key' : 'string') : match[3] !== undefined ? 'number' : match[4] !== undefined ? 'word' : 'plain';
    const last = tokens.at(-1);
    if (kind === 'plain' && last?.kind === 'plain') tokens[tokens.length - 1] = { text: last.text + match[0], kind };
    else tokens.push({ text: match[0], kind });
  }
  return tokens;
}

/** What Enter inserts: a new line indented like the current one, and two spaces further after an opening bracket. */
export function newLineAt(text: string, caret: number): string {
  const line = text.slice(text.lastIndexOf('\n', caret - 1) + 1, caret);
  const indent = /^[ \t]*/.exec(line)![0];
  return `\n${indent}${/[{[]\s*$/.test(line) ? '  ' : ''}`;
}
