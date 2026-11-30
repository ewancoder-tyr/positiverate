import { Injectable } from '@angular/core';
import { ApiService } from './api.service';
import { Course, CourseChecklists, CourseManifest, CoursePage, CourseSection, CourseStage, ExerciseSpec, Figure, PageBlock, PlacedLesson, PracticeSkill, StepSpec, TaskSpec, TheoryTopic } from './api/contracts';

/** A lesson placed in the course: a stage, a section, and a number. */
export type Exercise = PlacedLesson;

export function stepsOf(task: TaskSpec): StepSpec[] {
  return task.pattern.steps;
}

export interface ExercisePlace {
  /** The stage page this exercise is listed on, for links back. */
  listPath: string;
  listLabel: string;
  prev?: Exercise;
  next?: Exercise;
}

const NO_COURSE: Course = { stages: [], practice: [] };

/**
 * The course on show as the server holds it: its stages, its lessons, and how the flown ones are graded.
 * Loaded once, before the first page, so pages read it directly and the page and the grader can never disagree.
 */
@Injectable({ providedIn: 'root' })
export class SyllabusService {
  private specs = new Map<string, ExerciseSpec>();

  /** False when the server couldn't be reached at startup, and there is nothing to show. */
  loaded = false;
  /** Undefined when no course is installed. */
  manifest: CourseManifest | undefined;
  course: Course = NO_COURSE;
  /** Undefined when the course has none. */
  checklists: CourseChecklists | undefined;
  /** Undefined when the course has none. */
  reference: CoursePage | undefined;
  /** The core topics first. */
  theory: TheoryTopic[] = [];
  /** Every lesson, in course order. */
  exercises: Exercise[] = [];
  /** The practice lessons beside the course: never locked, in no stage, and not counted in its progress. */
  practice: Exercise[] = [];

  get skills(): PracticeSkill[] {
    return this.course.practice ?? [];
  }

  get stages(): CourseStage[] {
    return this.course.stages;
  }

  /** With no course installed there is nothing to read, and the Courses page says so. */
  async load(api: ApiService): Promise<void> {
    try {
      if (api.courseId === null) this.loaded = true;
      else this.use(await api.syllabus());
    } catch {
      this.loaded = false;
    }
  }

  use(syllabus: { manifest?: CourseManifest; course: Course; lessons: PlacedLesson[]; practice?: PlacedLesson[]; exercises: ExerciseSpec[]; checklists?: CourseChecklists; reference?: CoursePage; theory?: TheoryTopic[] }): void {
    this.manifest = syllabus.manifest;
    this.checklists = syllabus.checklists;
    this.reference = syllabus.reference;
    this.theory = syllabus.theory ?? [];
    this.course = syllabus.course;
    this.exercises = syllabus.lessons;
    this.practice = syllabus.practice ?? [];
    this.specs = new Map(syllabus.exercises.map((e) => [e.exerciseId, e]));
    this.loaded = true;
  }

  /** The aircraft's name, or its ICAO type when the course gives no name. */
  get aircraftName(): string {
    return this.manifest?.aircraftName ?? this.manifest?.aircraft ?? '';
  }

  /** In the reference page's order. */
  figures(ids: string[]): Figure[] {
    return (this.reference?.blocks ?? []).flatMap((b) => b.figures ?? []).filter((f) => ids.includes(f.id));
  }

  /** In the course's order. */
  topics(ids: string[]): TheoryTopic[] {
    return this.theory.filter((t) => ids.includes(t.id));
  }

  picture(name: string): string {
    return `/api/courses/${this.manifest?.id}/images/${encodeURIComponent(name)}`;
  }

  block(id: string | undefined): PageBlock | undefined {
    return id ? this.reference?.blocks.find((b) => b.id === id) : undefined;
  }

  /** Undefined for a lesson that isn't flown. */
  spec(exerciseId: string): ExerciseSpec | undefined {
    return this.specs.get(exerciseId);
  }

  /** The lesson an exercise passes: its own id, or the lesson it is another way to fly. */
  lessonOf(exerciseId: string): string {
    return this.specs.get(exerciseId)?.alternativeOf ?? exerciseId;
  }

  /** Every exercise that passes the lesson, its own first. One for nearly every flown lesson, none for one that isn't flown. */
  waysOf(lessonId: string): ExerciseSpec[] {
    const own = this.specs.get(lessonId);
    return own ? [own, ...[...this.specs.values()].filter((e) => e.alternativeOf === lessonId)] : [];
  }

  /** The lesson, found by its id or by the id of any of its exercises. */
  exerciseById(id: string): Exercise | undefined {
    const lesson = this.lessonOf(id);
    return this.exercises.find((e) => e.id === lesson) ?? this.practice.find((e) => e.id === lesson);
  }

  isPractice(id: string): boolean {
    return this.practice.some((e) => e.id === id);
  }

  skillOf(exercise: Exercise | undefined): PracticeSkill | undefined {
    return this.skills.find((s) => s.id === exercise?.section && this.isPractice(exercise.id));
  }

  sectionOf(exercise: Exercise | undefined): CourseSection | undefined {
    return this.stages.flatMap((stage) => stage.sections).find((s) => s.id === exercise?.section);
  }

  stageTitle(stage: number): string | undefined {
    return this.stages.find((s) => s.number === stage)?.title;
  }

  placeOf(exerciseId: string): ExercisePlace | undefined {
    const id = this.lessonOf(exerciseId);
    if (this.isPractice(id)) return { listPath: '/practice', listLabel: 'Practice' };
    const index = this.exercises.findIndex((e) => e.id === id);
    if (index < 0) return undefined;
    const stage = this.exercises[index].stage;
    return {
      listPath: `/plan/${stage}`,
      listLabel: `Stage ${stage}`,
      prev: this.exercises[index - 1],
      next: this.exercises[index + 1],
    };
  }
}
