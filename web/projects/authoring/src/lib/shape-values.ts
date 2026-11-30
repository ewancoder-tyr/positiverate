import { FieldInfo, KindInfo, KindParameter, ShapeInfo } from './contracts';

/** What the engine says of a value: its type, what it is made of, and the values it can have. */
export type ValueKind = Pick<KindParameter, 'type' | 'of' | 'choices' | 'refers'>;

/** The property that names the kind in each family: a check by its `type`. */
export const NAMED_BY = { check: 'type', condition: 'op', pattern: 'kind' } as const;
export type Family = keyof typeof NAMED_BY;

/** What a form needs of the engine's description. */
export interface FormContext {
  readonly shapes: readonly ShapeInfo[];
  readonly kinds: Readonly<Record<Family, readonly KindInfo[]>>;
  readonly fields: readonly FieldInfo[];
}

export function isFamily(type: string): type is Family {
  return type in NAMED_BY;
}

export type Json = string | number | boolean | null | Json[] | { [name: string]: Json };
export type JsonObject = Record<string, Json>;

const PLAIN = ['number', 'text', 'flag', 'field', 'check', 'condition', 'pattern'];

/** The kind of each value in a list or a map, read from the engine's one word for it: "text", a shape's name, "list of text". */
export function inside(kind: ValueKind): ValueKind {
  const of = kind.of ?? 'text';
  for (const collection of ['list', 'map']) {
    if (of.startsWith(`${collection} of `)) return { type: collection, of: of.slice(collection.length + 4), choices: kind.choices, refers: kind.refers };
  }
  return PLAIN.includes(of) ? { type: of, choices: kind.choices, refers: kind.refers } : { type: 'object', of };
}

/** A shape's properties, or those of the kind the value says it is. */
export function parametersOf(kind: ValueKind, value: Json | undefined, context: FormContext): readonly KindParameter[] {
  if (isFamily(kind.type)) {
    const named = isObject(value) ? value[NAMED_BY[kind.type]] : undefined;
    return context.kinds[kind.type].find((k) => k.name === named)?.parameters ?? [];
  }
  return context.shapes.find((s) => s.name === kind.of)?.parameters ?? [];
}

/** An object starts with only its required properties; a check, a condition, or a pattern starts as the first kind there is. */
export function startOf(kind: ValueKind, context: FormContext): Json {
  switch (kind.type) {
    case 'text':
    case 'field':
      return kind.choices?.[0] ?? '';
    case 'number':
      return 0;
    case 'flag':
      return false;
    case 'list':
      return [];
    case 'map':
      return {};
    case 'check':
    case 'condition':
    case 'pattern':
      return asKind(kind.type, context.kinds[kind.type][0]?.name ?? '', {}, context);
    case 'object':
      return required(parametersOf(kind, undefined, context), {}, context);
    default:
      return {};
  }
}

/** Keeps what the new kind can also hold, drops the rest, and adds what the new kind requires. */
export function asKind(family: Family, name: string, from: JsonObject, context: FormContext): JsonObject {
  const parameters = context.kinds[family].find((k) => k.name === name)?.parameters ?? [];
  const kept = Object.fromEntries(Object.entries(from).filter(([key]) => parameters.some((p) => p.name === key)));
  return { [NAMED_BY[family]]: name, ...required(parameters, kept, context) };
}

/** Adds a start value for each required property that is missing. */
function required(parameters: readonly KindParameter[], has: JsonObject, context: FormContext): JsonObject {
  return { ...Object.fromEntries(parameters.filter((p) => p.required && !(p.name in has)).map((p) => [p.name, startOf(p, context)])), ...has };
}

/** "holdSeconds" becomes "Hold seconds". */
export function labelOf(name: string): string {
  const words = name.replace(/([a-z0-9])([A-Z])/g, '$1 $2').toLowerCase();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

/**
 * A number, or a course variable by its name ("$vy").
 * Anything else is kept as typed, for the school's reader to refuse in its own words.
 */
export function numberOf(typed: string): Json {
  const text = typed.trim();
  if (text === '') return null;
  return /^\$/.test(text) || !Number.isFinite(Number(text)) ? text : Number(text);
}

/** A few words that tell one item in a list from the next. */
export function summaryOf(value: Json, index: number): string {
  if (typeof value === 'object' && value !== null && !Array.isArray(value)) {
    for (const name of ['title', 'label', 'text', 'id', 'item', 'q', 'say', 'number']) {
      const named = value[name];
      if (typeof named === 'string' && named) return named.length > 80 ? `${named.slice(0, 80)}…` : named;
      if (typeof named === 'number') return `${labelOf(name)} ${named}`;
    }
    // A condition reads as it is written: airspeedKt near 100.
    if (typeof value['field'] === 'string' && typeof value['op'] === 'string') return `${value['field']} ${value['op']} ${value['value'] ?? ''}`.trim();
    for (const named of Object.values(NAMED_BY)) if (typeof value[named] === 'string') return value[named] as string;
  }
  return `${index + 1}`;
}

export function isObject(value: Json | undefined): value is JsonObject {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}
