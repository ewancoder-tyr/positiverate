import { LessonSummary } from './contracts';
import { Json, JsonObject, isObject } from './shape-values';

/**
 * The outline as `course.json` holds it: stages, each of sections, each naming its lessons in the order they are taken.
 * Every function returns the whole changed value and leaves what it does not understand as it is.
 */

/** Each counted from 0. */
export interface LessonPlace {
  readonly stage: number;
  readonly section: number;
  readonly lesson: number;
}

function list(value: Json | undefined): Json[] {
  return Array.isArray(value) ? value : [];
}

export function stagesOf(course: Json | undefined): JsonObject[] {
  return isObject(course) ? list(course['stages']).filter(isObject) : [];
}

export function sectionsOf(stage: JsonObject): JsonObject[] {
  return list(stage['sections']).filter(isObject);
}

export function lessonsOf(section: JsonObject): string[] {
  return list(section['lessons']).filter((id): id is string => typeof id === 'string');
}

/** Renumbers the stages from 1. */
function withStages(course: Json | undefined, stages: JsonObject[]): JsonObject {
  return { ...(isObject(course) ? course : {}), stages: stages.map((stage, at) => ({ ...stage, number: at + 1 })) };
}

function withSections(course: Json | undefined, stage: number, change: (sections: JsonObject[]) => JsonObject[]): JsonObject {
  return withStages(course, stagesOf(course).map((s, at) => (at === stage ? { ...s, sections: change(sectionsOf(s)) } : s)));
}

function withLessons(course: Json | undefined, stage: number, section: number, change: (lessons: string[]) => string[]): JsonObject {
  return withSections(course, stage, (sections) => sections.map((s, at) => (at === section ? { ...s, lessons: change(lessonsOf(s)) } : s)));
}

/** section-1, section-2, and so on. */
function freeSectionId(course: Json | undefined): string {
  const taken = new Set(stagesOf(course).flatMap(sectionsOf).map((s) => s['id']));
  for (let n = taken.size + 1; ; n++) if (!taken.has(`section-${n}`)) return `section-${n}`;
}

function newSection(course: Json | undefined): JsonObject {
  return { id: freeSectionId(course), title: 'New section', summary: 'What these lessons have in common.', lessons: [] };
}

/** The new stage holds one empty section to put lessons in. */
export function addStage(course: Json | undefined): JsonObject {
  return withStages(course, [...stagesOf(course), { number: 0, title: 'New stage', summary: 'What this stage teaches.', sections: [newSection(course)] }]);
}

export function addSection(course: Json | undefined, stage: number): JsonObject {
  return withSections(course, stage, (sections) => [...sections, newSection(course)]);
}

export function setStage(course: Json | undefined, stage: number, change: JsonObject): JsonObject {
  return withStages(course, stagesOf(course).map((s, at) => (at === stage ? { ...s, ...change } : s)));
}

export function setSection(course: Json | undefined, stage: number, section: number, change: JsonObject): JsonObject {
  return withSections(course, stage, (sections) => sections.map((s, at) => (at === section ? { ...s, ...change } : s)));
}

function moved<T>(things: T[], index: number, by: number): T[] {
  const to = index + by;
  if (to < 0 || to >= things.length) return things;
  const next = [...things];
  [next[index], next[to]] = [next[to], next[index]];
  return next;
}

export function moveStage(course: Json | undefined, stage: number, by: -1 | 1): JsonObject {
  return withStages(course, moved(stagesOf(course), stage, by));
}

/** At the edge of its stage a section goes to the end of the stage before, or the start of the one after. */
export function moveSection(course: Json | undefined, stage: number, section: number, by: -1 | 1): JsonObject {
  const stages = stagesOf(course);
  const sections = sectionsOf(stages[stage]);
  const to = section + by;
  if (to >= 0 && to < sections.length) return withSections(course, stage, (all) => moved(all, section, by));

  const other = stage + by;
  if (other < 0 || other >= stages.length) return withStages(course, stages);
  const taken = sections[section];
  return withStages(course, stages.map((s, at) =>
    at === stage ? { ...s, sections: sections.filter((_, i) => i !== section) }
    : at === other ? { ...s, sections: by < 0 ? [...sectionsOf(s), taken] : [taken, ...sectionsOf(s)] }
    : s));
}

function flatSections(course: Json | undefined): { stage: number; section: number }[] {
  return stagesOf(course).flatMap((s, stage) => sectionsOf(s).map((_, section) => ({ stage, section })));
}

/**
 * At the edge of its section a lesson crosses into the section before or after, whatever stage that is in.
 * The first and the last lesson of the course stay where they are.
 */
export function moveLesson(course: Json | undefined, at: LessonPlace, by: -1 | 1): JsonObject {
  const lessons = lessonsOf(sectionsOf(stagesOf(course)[at.stage])[at.section]);
  const to = at.lesson + by;
  if (to >= 0 && to < lessons.length) return withLessons(course, at.stage, at.section, (all) => moved(all, at.lesson, by));

  const flat = flatSections(course);
  const next = flat[flat.findIndex((s) => s.stage === at.stage && s.section === at.section) + by];
  if (!next) return withStages(course, stagesOf(course));
  const id = lessons[at.lesson];
  const without = withLessons(course, at.stage, at.section, (all) => all.filter((_, i) => i !== at.lesson));
  return withLessons(without, next.stage, next.section, (all) => (by < 0 ? [...all, id] : [id, ...all]));
}

/** At the end of the section. */
export function placeLesson(course: Json | undefined, stage: number, section: number, id: string): JsonObject {
  return withLessons(course, stage, section, (all) => [...all, id]);
}

/** Its lessons keep their files and are in no section then. */
export function removeStage(course: Json | undefined, stage: number): JsonObject {
  return withStages(course, stagesOf(course).filter((_, at) => at !== stage));
}

export function removeSection(course: Json | undefined, stage: number, section: number): JsonObject {
  return withSections(course, stage, (sections) => sections.filter((_, at) => at !== section));
}

/** Lessons with a file that no section names. A school refuses a course with one. */
export function unplaced(course: Json | undefined, lessons: readonly LessonSummary[]): LessonSummary[] {
  const placed = new Set(stagesOf(course).flatMap(sectionsOf).flatMap(lessonsOf));
  return lessons.filter((lesson) => !placed.has(lesson.id));
}

export function kindOf(lesson: Pick<LessonSummary, 'kind' | 'flown'> | undefined): { word: string; tone: 'flown' | 'ground' | 'study' | 'check' | 'milestone' | 'missing' } {
  if (!lesson) return { word: 'No file', tone: 'missing' };
  if (lesson.flown) return { word: 'Flown', tone: 'flown' };
  switch (lesson.kind) {
    case 'study': return { word: 'Study', tone: 'study' };
    case 'drill': return { word: 'Questions', tone: 'check' };
    case 'milestone': return { word: 'Milestone', tone: 'milestone' };
    default: return { word: 'Ground', tone: 'ground' };
  }
}

/** Its file, when it has one, stays. */
export function dropLesson(course: Json | undefined, at: LessonPlace): JsonObject {
  return withLessons(course, at.stage, at.section, (all) => all.filter((_, i) => i !== at.lesson));
}
