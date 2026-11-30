import { Component, computed, input } from '@angular/core';
import { DraftFile } from './contracts';
import { Json, isObject } from './shape-values';

/** What a text in a file can name, by kind. */
export type References = Readonly<Record<string, readonly string[]>>;

/**
 * Lessons and exams come from the list of files, opening tasks and variables from their files,
 * and tasks and steps from the exercise being edited.
 */
export function referencesOf(files: readonly DraftFile[], entries: Json | undefined, variables: Json | undefined, value: Json | undefined): References {
  const named = (kind: string) => files.filter((f) => f.kind === kind).map((f) => f.path.replace(/^.*\//, '').replace(/\.json$/, ''));
  const tasks = isObject(value) && Array.isArray(value['tasks']) ? value['tasks'].filter(isObject) : [];
  const steps = tasks.flatMap((task) => (isObject(task['pattern']) && Array.isArray(task['pattern']['steps']) ? task['pattern']['steps'].filter(isObject) : []));
  const ids = (things: Record<string, Json>[]) => things.map((thing) => thing['id']).filter((id): id is string => typeof id === 'string');
  return {
    lesson: named('lessons/*.json'),
    exam: named('exams/*.json'),
    entry: isObject(entries) ? Object.keys(entries) : [],
    variable: Array.isArray(variables) ? ids(variables.filter(isObject)).map((id) => `$${id}`) : [],
    task: ids(tasks),
    step: [...new Set(ids(steps))],
  };
}

/**
 * One `datalist` per kind (`ref-lesson`, `ref-step`, `ref-variable`, ...), put in the document once by the page.
 * A field names the list it wants and still takes anything typed.
 */
@Component({
  selector: 'app-reference-lists',
  template: `
    @for (list of lists(); track list.name) {
      <datalist [id]="'ref-' + list.name">
        @for (value of list.values; track value) { <option [value]="value"></option> }
      </datalist>
    }
  `,
})
export class ReferenceLists {
  readonly references = input.required<References>();

  protected readonly lists = computed(() => Object.entries(this.references()).map(([name, values]) => ({ name, values })));
}
