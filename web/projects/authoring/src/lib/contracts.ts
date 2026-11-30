// Generated from the server's C# types. Don't edit: change the C# type, then run
//   UPDATE_SNAPSHOTS=1 dotnet test tests/PositiveRate.Server.Tests --filter Contracts

export interface AddLessonRequest {
  id: string;
  title: string;
  kind: string;
  section: string;
}

export interface ApplyPresetRequest {
  inputs: Record<string, string>;
}

export interface AuthoringError {
  error: string;
}

export interface AuthoringState {
  abilities: HostAbilities;
  drafts: DraftSummary[];
  courses: StartingCourse[];
}

export type CheckStatus = 'pass' | 'fail' | 'not-checked' | 'manual' | 'noted';

export interface CourseOrigin {
  id: string;
  version: number;
}

export interface DraftDetail {
  id: string;
  title: string;
  version?: number;
  unfinished: boolean;
  problem?: string;
  stages?: number;
  lessons?: number;
  exercises?: number;
  clonedFrom?: CourseOrigin;
  inSchool?: number;
  published?: number;
  nextVersion: number;
  undo?: string;
  redo?: string;
  inSchoolTrial?: boolean;
}

export interface DraftFile {
  path: string;
  kind: string;
}

export interface DraftFileText {
  path: string;
  kind: string;
  text: string;
}

export interface DraftSummary {
  id: string;
  title: string;
  version?: number;
  unfinished: boolean;
}

export interface EngineInfo {
  courseFormat: number;
  graderVersion: string;
  fields: FieldInfo[];
  checks: KindInfo[];
  conditions: KindInfo[];
  patterns: KindInfo[];
  systems: string[];
  strictnessCategories: string[];
  levelFactors: number[];
  lessonKinds: string[];
  blockTypes: string[];
  files: KindParameter[];
  shapes: ShapeInfo[];
}

export interface FieldInfo {
  name: string;
  label: string;
  unit: string;
  digits?: number;
  kind?: string;
}

export interface HistoryStep {
  path?: string;
  draft: DraftDetail;
}

export interface HostAbilities {
  tryInSchool: boolean;
  captureFromSim: boolean;
  regradeRecordings: boolean;
}

export interface HostRecording {
  id: string;
  courseId: string;
  at: string;
  score: number;
  passed: boolean;
}

export interface KindInfo {
  name: string;
  summary: string;
  parameters: KindParameter[];
}

export interface KindParameter {
  name: string;
  type: string;
  required: boolean;
  of?: string;
  choices?: string[];
  help?: string;
  refers?: string;
}

export interface LessonSummary {
  id: string;
  title: string;
  kind: string;
  flown: boolean;
}

export interface PresetInfo {
  id: string;
  group: string;
  title: string;
  summary: string;
  inputs: PresetInput[];
}

export interface PresetInput {
  name: string;
  label: string;
  type: string;
  start: string;
  help?: string;
  capture?: boolean;
}

export interface PublishedDraft {
  version: number;
}

export interface Regraded {
  scoreBefore?: number;
  passedBefore?: boolean;
  scoreNow: number;
  passedNow: boolean;
  checks: RegradedCheck[];
}

export interface RegradedCheck {
  taskId: string;
  checkId: string;
  label: string;
  expectedBefore?: string;
  actualBefore?: string;
  statusBefore?: CheckStatus;
  scoreBefore?: number;
  expectedNow: string;
  actualNow: string;
  statusNow: CheckStatus;
  scoreNow?: number;
}

export interface SaveFileRequest {
  text: string;
}

export interface ShapeInfo {
  name: string;
  parameters: KindParameter[];
}

export interface SimReadings {
  values?: Record<string, number>;
}

export interface StartDraftRequest {
  from?: string;
  id?: string;
  title?: string;
  author?: string;
}

export interface StartedDraft {
  id: string;
}

export interface StartingCourse {
  id: string;
  title: string;
  version: number;
}
