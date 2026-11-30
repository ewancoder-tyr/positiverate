import { FieldInfo } from '../api/contracts';

/** A condition as an exercise writes it, or as the server reports it for the step being flown. */
export interface Goal {
  field: string;
  op: string;
  value: number;
  tol?: number;
  other?: string;
}

/** Ratios show as percent, flags as on or off. */
type FieldMeta = Pick<FieldInfo, 'label' | 'unit' | 'digits' | 'kind'>;

/** Given by the server once, before the first page. A field without an entry is shown by its name. */
let FIELDS: Record<string, FieldMeta> = {};

export function useFields(fields: FieldInfo[]): void {
  FIELDS = Object.fromEntries(fields.map((f) => [f.name, f]));
}

function meta(field: string): FieldMeta {
  return FIELDS[field] ?? { label: field, unit: '' };
}

function num(field: string, value: number): string {
  const m = meta(field);
  if (m.kind === 'ratio') return `${Math.round(value * 100)}%`;
  const digits = m.digits ?? 0;
  return `${value.toFixed(digits).replace('-', '−')}${m.unit}`;
}

function bankSide(value: number): string {
  return `${num('bankDeg', Math.abs(value))} ${value < 0 ? 'left' : 'right'}`;
}

/** The target and margin of one condition, in words: "90 to 110 kts", "within ±3°". */
export function describeGoal(c: Goal): string {
  const m = meta(c.field);
  const v = c.value;
  const tol = c.tol ?? 0;
  if (m.kind === 'flag') return c.op === '>=' ? 'on' : 'off';
  // A band that isn't a round target with a round margin reads better by its ends: "8 to 25° right".
  if (c.field === 'bankDeg' && c.op === 'near' && !Number.isInteger(v) && Math.abs(v) > tol) return `${num(c.field, Math.abs(v) - tol).replace('°', '')} to ${bankSide(v < 0 ? v - tol : v + tol)}`;
  if (c.field === 'bankDeg' && c.op === 'near') return `${bankSide(v)}, ±${num(c.field, tol)}`;
  if (c.field === 'bankDeg' && c.op === '<=' && v < 0) return `at least ${bankSide(v)}`;
  if (c.field === 'bankDeg' && c.op === '>=' && v > 0) return `at least ${bankSide(v)}`;
  if (c.field === 'verticalSpeedFpm' && c.op === '<=' && v < 0) return `descending at least ${num(c.field, -v)}`;
  if (c.field === 'verticalSpeedFpm' && c.op === '>=' && v === 0) return 'climbing, never level or descending';
  if (c.field === 'verticalSpeedFpm' && c.op === '>=' && v > 0) return `climbing at least ${num(c.field, v)}`;
  switch (c.op) {
    case 'near': return `${num(c.field, v - tol).replace(m.unit || '\u0000', '')} to ${num(c.field, v + tol)}`;
    case 'absnear': return `${num(c.field, v)} ±${num(c.field, tol)}, either side`;
    case 'abs<=': return `within ±${num(c.field, v)}`;
    case 'abs>=': return `at least ${num(c.field, v)}, either side`;
    case '>=': return `at least ${num(c.field, v)}`;
    case '<=': return `at most ${num(c.field, v)}`;
    case 'rise': return `up at least ${num(c.field, v)} from when called`;
    case 'drop': return `down at least ${num(c.field, v)} from when called`;
    case 'within': return `within ±${num(c.field, v)} of when called`;
    case 'lost<=': return `no more than ${num(c.field, v)} below when called`;
    case 'steady': return `steady, moving less than ±${num(c.field, v)}`;
    case 'past45': return 'at or behind the 45° line';
    case 'traveled': return `at least ${num(c.field, v)} from ${c.other ? 'the departure point' : 'where it was called'}`;
    case 'backWithin': return `within ${num(c.field, v)} of ${c.other ? 'the departure point' : 'where it was called'}`;
    case 'away>=': return `at least ${v} m from where it began`;
    case 'away<=': return `within ${v} m of where it began`;
    case 'apart<=': return `even with the other, within ${num(c.field, v)}`;
    case 'turned': return v === 0 ? `within ±${num(c.field, tol || 10)} of where it started` : `turned ${num(c.field, Math.abs(v))} ${v < 0 ? 'left' : 'right'}, ±${num(c.field, tol || 10)}`;
    default: return `${c.op} ${num(c.field, v)}`;
  }
}

export function goalLabel(field: string): string {
  return meta(field).label;
}

/** The live reading for a condition. "steady" and relative ops show how far the field has moved. */
export function describeActual(c: { field: string; op: string }, actual: number | undefined | null): string {
  if (actual === undefined || actual === null) return c.op === 'steady' ? 'not yet' : 'not reported';
  const m = meta(c.field);
  if (m.kind === 'flag') return actual >= 1 ? 'on' : 'off';
  if (c.op === 'steady') return `moved ${num(c.field, actual)}`;
  if (c.op === 'away>=' || c.op === 'away<=') return `${actual.toFixed(actual < 20 ? 1 : 0)} m`;
  if (c.op === 'apart<=') return `${num(c.field, actual)} apart`;
  if (c.op === 'rise' || c.op === 'drop' || c.op === 'within' || c.op === 'lost<=') return `${actual >= 0 ? '+' : ''}${num(c.field, actual)}`;
  if (c.op === 'turned') return `turned ${num(c.field, Math.abs(actual))} ${actual < 0 ? 'left' : actual > 0 ? 'right' : ''}`.trim();
  if (c.field === 'bankDeg' && Math.abs(actual) >= 0.5) return bankSide(actual);
  return num(c.field, actual);
}

/**
 * Where a reading sits in its margin: 0 on target, ±1 at the edge of the margin, beyond that outside it.
 * Only targets with a middle have one: "at least" and "at most" have no place to aim the needle at.
 */
export function goalOffset(g: Goal & { actual?: number | null }): number | undefined {
  if (g.actual === undefined || g.actual === null || meta(g.field).kind === 'flag') return undefined;
  const signedAngle = (degrees: number) => (((degrees % 360) + 540) % 360) - 180;
  const from = (center: number, margin: number | undefined, angle = false) => {
    if (!margin || margin <= 0) return undefined;
    const off = g.actual! - center;
    return (angle ? signedAngle(off) : off) / margin;
  };
  switch (g.op) {
    case 'near': return from(g.value, g.tol, g.field.startsWith('heading'));
    case 'absnear': return g.tol ? (Math.abs(g.actual) - g.value) / g.tol : undefined;
    case 'abs<=':
    case 'within': return from(0, g.value);
    case 'turned': return from(g.value, g.tol || 10, true);
    default: return undefined;
  }
}

/** A limit of the whole task measures from where the task began, not from when a step was called. */
export function describeThroughout(c: Goal): string {
  return describeGoal(c).replace(/(of|below) (when called|where it started)$/, '$1 where the task began');
}

/** "Airspeed 90 to 110 kts · Bank within ±3°", for a step's goals at a glance. */
export function goalSummary(conditions: Goal[]): string {
  return conditions.map((c) => `${goalLabel(c.field)} ${describeGoal(c)}`).join(' · ');
}
