import { Type, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ApiService } from '../api.service';
import { Course, CourseChecklists, CourseManifest, CoursePage, ExerciseSpec, LiveState, PlacedLesson, StudentPreferences, StudentState, TheoryTopic } from '../api/contracts';
import { LiveService } from '../live.service';
import { ProgressService } from '../progress.service';
import { SyllabusService } from '../syllabus.service';
import { FIRST_SOLO, checklistsFile, courseFile, fieldsFile, lessonFiles, manifestFile, referenceFile, syllabusFiles, theoryFile } from './syllabus-files.spec-helper';
import { useFields } from '../data/goals';

// What the test browser lacks: charts watch their own width, and the instructor's voice plays audio.
const nothing = () => undefined;
globalThis.ResizeObserver ??= class {
  observe = nothing;
  unobserve = nothing;
  disconnect = nothing;
};
HTMLMediaElement.prototype.play = () => Promise.resolve();

export interface Syllabus {
  /** What the course says about itself. A made-up course has none. */
  manifest?: CourseManifest;
  course: Course;
  lessons: PlacedLesson[];
  practice?: PlacedLesson[];
  exercises: ExerciseSpec[];
  checklists?: CourseChecklists;
  reference?: CoursePage;
  theory?: TheoryTopic[];
}

/**
 * The real syllabus, placed as the server places it: a lesson takes its stage and number from the course.
 * C172 PPL: First Solo unless another course is named.
 */
export function realSyllabus(id = FIRST_SOLO): Syllabus {
  const course = courseFile(id);
  const files = new Map(lessonFiles(id).map((l) => [l.id, l]));
  const lessons = course.stages.flatMap((stage) =>
    stage.sections.flatMap((section, s) =>
      section.lessons.map((id, l): PlacedLesson => ({ ...files.get(id)!, stage: stage.number, code: `${s + 1}.${l + 1}`, section: section.id })),
    ),
  );
  const practice = course.practice.flatMap((skill, s) =>
    skill.lessons.map((id, l): PlacedLesson => ({ ...files.get(id)!, stage: 0, code: `P${s + 1}.${l + 1}`, section: skill.id })),
  );
  return { manifest: manifestFile(id), course, lessons, practice, exercises: Object.values(syllabusFiles(id)), checklists: checklistsFile(id), reference: referenceFile(id), theory: theoryFile(id) };
}

/** Set by the test in place of the server's stream. */
export class FakeLive {
  readonly state = signal<LiveState | null>(null);
  readonly serverDown = signal(false);
}

/** The student's progress as a server would keep it: what the test starts it with, changed by what the page sends. */
export function studentServer(done: string[] = [], preferences: StudentPreferences = {}): Pick<ApiService, 'student' | 'setLessonDone' | 'savePreferences'> & { state: StudentState } {
  const server = {
    state: { done: Object.fromEntries(done.map((id) => [id, '2026-11-01T10:00:00.000Z'])), preferences } as StudentState,
    student: () => Promise.resolve(server.state),
    setLessonDone: (id: string, isDone: boolean, at?: string) => {
      const next = { ...server.state.done };
      if (isDone) next[id] ??= at ?? '2026-11-02T10:00:00.000Z';
      else delete next[id];
      server.state = { ...server.state, done: next };
      return Promise.resolve(server.state);
    },
    savePreferences: (saved: StudentPreferences) => {
      server.state = { ...server.state, preferences: saved };
      return Promise.resolve(server.state);
    },
  };
  return server;
}

/** Every call fails, as when the server is down, unless the test gives an answer for it. */
function offlineApi(answers: Partial<ApiService>): ApiService {
  const real = new ApiService();
  const down = () => Promise.reject(new Error('The server isn’t running.'));
  const calls = Object.keys(real).filter((name) => !['speechUrl', 'courseVoiceUrl', 'courseId'].includes(name)) as (keyof ApiService)[];
  return Object.assign(real, Object.fromEntries(calls.map((name) => [name, down])), { setUpAndWait: down }, answers);
}

export interface PageOptions {
  syllabus: Syllabus;
  /** What the server answers. A call the test doesn't answer fails. */
  api?: Partial<ApiService>;
  /** Route inputs, such as the id of the exercise shown. */
  inputs?: Record<string, unknown>;
  /** Exercises already marked as done. */
  done?: string[];
  /** The student's preferences, where they differ from a new student's. */
  preferences?: StudentPreferences;
  /** What the browser has stored, by key without the app's prefix. */
  stored?: Record<string, string>;
  /** Changes to the test bed before the page is created, such as a stand-in for a component the test browser can't run. */
  prepare?: () => void;
}

export interface Page<T> {
  fixture: ComponentFixture<T>;
  element: HTMLElement;
  live: FakeLive;
  /** The student's progress and preferences as the server now holds them. */
  student(): StudentState;
  /** The page's text, with runs of white space collapsed. */
  text(): string;
  /** The text of every element matching the selector. */
  texts(selector: string): string[];
  /** Clicks the first button or link with exactly this text. */
  click(text: string): Promise<void>;
  /** Lets pending answers arrive and the page redraw. */
  settle(): Promise<void>;
}

const tidy = (text: string | null | undefined) => (text ?? '').replace(/\s+/g, ' ').trim();

/** Puts one page on the screen, with a syllabus, a server that answers what the test says, and a live state the test controls. */
export async function showPage<T>(component: Type<T>, options: PageOptions): Promise<Page<T>> {
  localStorage.clear();
  for (const [key, value] of Object.entries(options.stored ?? {})) localStorage.setItem(`positiverate.${key}`, value);

  const live = new FakeLive();
  const student = studentServer(options.done, options.preferences);
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({
    providers: [provideRouter([]), { provide: ApiService, useValue: offlineApi({ ...student, ...options.api }) }, { provide: LiveService, useValue: live }],
  });
  options.prepare?.();
  useFields(fieldsFile());
  TestBed.inject(ApiService).courseId = options.syllabus.manifest?.id ?? null;
  TestBed.inject(SyllabusService).use(options.syllabus);
  await TestBed.inject(ProgressService).load();

  const fixture = TestBed.createComponent(component);
  for (const [name, value] of Object.entries(options.inputs ?? {})) fixture.componentRef.setInput(name, value);
  const element = fixture.nativeElement as HTMLElement;

  const settle = async () => {
    // Twice: an answer that arrives can start another request.
    for (let i = 0; i < 2; i++) {
      await fixture.whenStable();
      await new Promise((resolve) => setTimeout(resolve));
      fixture.detectChanges();
    }
  };
  await settle();

  return {
    fixture,
    element,
    live,
    student: () => student.state,
    settle,
    text: () => tidy(element.textContent),
    texts: (selector) => [...element.querySelectorAll(selector)].map((e) => tidy(e.textContent)),
    click: async (text) => {
      const target = [...element.querySelectorAll<HTMLElement>('button, a, summary')].find((e) => tidy(e.textContent) === text);
      if (!target) throw new Error(`Nothing to click with the text "${text}".`);
      target.click();
      await settle();
    },
  };
}
