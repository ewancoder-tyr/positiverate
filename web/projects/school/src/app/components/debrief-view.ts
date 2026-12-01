import { AttemptDetail, ExerciseSpec, FocusField, GradeResult, TaskResult, TaskSpec } from '../api.service';
import { ChartMark, ChartPoint, ChartRef } from 'charts';

/** Each task's charts begin and end this long outside the task, so its start and end are seen in context. */
const PADDING_S = 5;

export interface ChartView {
  field: string;
  label: string;
  unit: string;
  points: ChartPoint[];
  refs: ChartRef[];
  marks: ChartMark[];
}

export interface TaskView {
  spec: TaskSpec;
  result: TaskResult;
  charts: ChartView[];
}

/** In the exercise's order. A task the grade doesn't mention, as when the try was at another part, is left out. */
export function taskViews(attempt: AttemptDetail, spec: ExerciseSpec, grade: GradeResult): TaskView[] {
  return spec.tasks.flatMap((taskSpec) => {
    const result = grade.tasks.find((t) => t.taskId === taskSpec.id);
    // A task that names its charts shows only those, and an opening task, which is not graded, shows none.
    const focus = taskSpec.opening ? [] : spec.focus.filter((f) => !taskSpec.charts || taskSpec.charts.includes(f.field));
    return result ? [{ spec: taskSpec, result, charts: charts(attempt, focus, result) }] : [];
  });
}

/** Time is counted from the first sample shown. */
function charts(attempt: AttemptDetail, focus: FocusField[], result: TaskResult): ChartView[] {
  if (result.startS === undefined || result.endS === undefined) return [];

  const inRange = attempt.samples.filter((s) => s.t >= result.startS! - PADDING_S && s.t <= result.endS! + PADDING_S);
  const origin = inRange[0]?.t ?? 0;
  const unique = <T extends { label: string }>(items: T[]) => items.filter((x, i) => items.findIndex((y) => y.label === x.label) === i);

  return focus.map((f) => ({
    field: f.field,
    label: f.label,
    unit: f.unit,
    points: inRange.flatMap((s) => {
      const v = s.values[f.field];
      return v === null || v === undefined ? [] : [{ t: s.t - origin, v }];
    }),
    refs: unique(result.refs.filter((r) => r.field === f.field)),
    marks: unique(result.marks.filter((m) => m.field === f.field).map((m) => ({ t: m.t - origin, label: m.label }))),
  }));
}
