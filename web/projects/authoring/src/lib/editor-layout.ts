import { labelOf } from './shape-values';

/**
 * Which properties of a thing an author meets first. Everything else is under Advanced, never hidden.
 * Layout only: what a property is, what it can hold, and its help come from the engine's description.
 * A name that begins with "?" is shown first only when the thing has it.
 */
export const MAIN = {
  CourseManifest: ['title', 'summary', 'author', 'aircraft', 'aircraftName', 'unfinished'],
  Lesson: ['title', 'tagline', 'briefing', 'inBrief', 'setup', 'sections', 'standards', '?study', '?drill', '?milestone', '?exam', '?trials'],
  ExerciseSpec: ['entry', 'setUp'],
  TaskSpec: ['title'],
  StepSpec: ['conditions', 'holdSeconds', 'id'],
  check: ['label', 'field', 'other', 'gateField', 'target', 'limit', 'min', 'max', 'beyond', 'moveDelta', 'unit', 'step', 'category', 'text'],
} as const satisfies Readonly<Record<string, readonly string[]>>;

const LABELS: Readonly<Record<string, string>> = {
  'Lesson.tagline': 'Tagline',
  'Lesson.briefing': 'Briefing',
  'Lesson.inBrief': 'In brief',
  'Lesson.setup': 'Before the pilot begins',
  'Lesson.sections': 'Procedure',
  'Lesson.standards': 'Standards',
  'Lesson.drill': 'Questions',
  'Lesson.milestone': 'What the pilot can do now',
  'Lesson.study': 'Material to study',
  'ExerciseSpec.entry': 'Starts from',
  'ExerciseSpec.setUp': 'Where the aircraft is placed',
  'ExerciseSpec.focus': 'Charted in the debrief',
  'StepSpec.conditions': 'Done when',
  'StepSpec.holdSeconds': 'Held for (seconds)',
  'StepSpec.id': 'Step id',
  'StepSpec.text': 'Shown to the pilot',
  'TaskSpec.how': 'How to fly it',
  'TaskSpec.guide': 'Everything the instructor says',
  'TaskSpec.throughout': 'Limits over the whole task',
  'check.label': 'Called in the debrief',
  'check.field': 'Reading',
  'check.limit': 'Limit',
  'check.step': 'Looks at the step',
  'check.category': 'Strictness category',
  'CourseManifest.unfinished': 'Unfinished (marked WIP)',
  'CourseManifest.aircraft': 'Aircraft (ICAO type)',
  'CourseManifest.aircraftName': 'Aircraft, as pages name it',
};

/** The name in words, unless LABELS has a better one. */
export function labelFor(owner: string | undefined, name: string): string {
  return LABELS[`${owner}.${name}`] ?? labelOf(name);
}

/** A course's files in a flight school's words. */
export const FILES: Readonly<Record<string, { readonly title: string; readonly about: string }>> = {
  'manifest.json': { title: 'Course details', about: 'The name, the author, the aircraft.' },
  'course.json': { title: 'Welcome, links, and required hours', about: 'What the course says of itself beyond its syllabus.' },
  'variables.json': { title: 'Variables', about: 'Speeds and other figures written once and used by name, such as $vy.' },
  'entries.json': { title: 'Starting states', about: 'Shared openings a flown part starts from: level flight, a climb.' },
  'checklists.json': { title: 'Checklists', about: 'The Checklists tab of the course.' },
  'reference.json': { title: 'Reference page', about: 'Speeds, limits, and figures on one page.' },
  'theory.json': { title: 'Theory', about: 'Topics that lessons link to.' },
};
