// Generated from the server's C# types. Don't edit: change the C# type, then run
//   UPDATE_SNAPSHOTS=1 dotnet test tests/PositiveRate.Server.Tests --filter Contracts

export interface AircraftTotal {
  aircraft: string;
  seconds: number;
}

/** The field and the one named in 'pair' are within the value of each other: two toe brakes pressed evenly. */
export interface ApartAtMostCondition {
  op: 'apart<=';
  pair: string;
  field: string;
  value: number;
}

/** The field is at least the value. */
export interface AtLeastCondition {
  op: '>=';
  field: string;
  value: number;
}

/** The field is at most the value. */
export interface AtMostCondition {
  op: '<=';
  field: string;
  value: number;
}

/** The field is between min and max at the moment a step is completed. With fromStep, its change since that earlier step was completed. */
export interface AtStepCheck {
  type: 'atStep';
  field: string;
  unit?: string;
  step: string;
  min: number;
  max: number;
  abs?: boolean;
  fromStep?: string;
  angle?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface AttemptDetail {
  id: string;
  courseId: string;
  exerciseId: string;
  status: AttemptStatus;
  startedAt: string;
  finishedAt?: string;
  startSimS: number;
  flightId: string;
  aircraft?: string;
  grade?: GradeResult;
  marks: Mark[];
  summary?: MarkSummary;
  fields: string[];
  samples: ChartSample[];
  shownTries: number[];
  sittings?: number;
  telemetryKept?: boolean;
}

export type AttemptStatus = 'recording' | 'finished' | 'abandoned';

export interface AttemptSummary {
  id: string;
  startedAt: string;
  score: number;
  tries: number;
  assessedPassed: boolean;
  passed: boolean;
  waivedCount: number;
  syllabusVersion: number;
  graderVersion: string;
  partsPassed: string[];
  partScores: Record<string, number>;
  partsFlown: string[];
  flightId: string;
  level?: number;
  captain?: boolean;
  noted?: boolean;
}

export interface AutoEndRequest {
  enabled: boolean;
}

/** The aircraft is at least the value, in metres, from where it was when the step began or when the step named in 'other' ended. The field is latitudeDeg. */
export interface AwayAtLeastCondition {
  op: 'away>=';
  other?: string;
  field: string;
  value: number;
}

/** The aircraft is within the value, in metres, of where it was when the step began or when the step named in 'other' ended. The field is latitudeDeg. */
export interface AwayAtMostCondition {
  op: 'away<=';
  other?: string;
  field: string;
  value: number;
}

/** The aircraft is within the value, in nautical miles, of where it was when the step began or when the step named in 'other' ended. The field is latitudeDeg. */
export interface BackWithinCondition {
  op: 'backWithin';
  other?: string;
  field: string;
  value: number;
}

export interface BackupRestored {
  recordings: number;
  flights: number;
  madeAt: string;
  flightsWithoutReplays: number;
  keptAside: string;
}

export interface BackupSizes {
  progressBytes: number;
  progressPackedBytes: number;
  replayBytes: number;
  replayFlights: number;
  recordings: number;
  flights: number;
}

/** The field stays within the limit of a target, either side of zero: a bank of 45° left or right. */
export interface BandAbsCheck {
  type: 'bandAbs';
  target: number;
  limit: number;
  ideal?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

/** The field stays within the limit of a target. The target takes the direction of the maneuver. With relativeTo, the target is a change since that step was completed; with angle, a heading. */
export interface BandCheck {
  type: 'band';
  target: number;
  relativeTo?: string;
  angle?: boolean;
  limit: number;
  ideal?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface CatalogCourse {
  id: string;
  version: number;
  title: string;
  summary: string;
  author: string;
  aircraft: string;
  stages: number;
  lessons: number;
  official: boolean;
  size: number;
  state: string;
  updatedAt: string;
  addedAt: string;
  aircraftName?: string;
  licence?: string;
  installedVersion?: number;
  laterVersion?: number;
  unfinished?: boolean;
}

export interface CatalogResponse {
  state: string;
  courses: CatalogCourse[];
  host?: string;
  problem?: string;
}

/** The field moves at least the target away from its level-flight value, in the direction of sign. */
export interface ChangeCheck {
  type: 'change';
  target: number;
  sign?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

/** The field has changed by the value, within the tolerance, since the step began or since the step named in 'other' ended: 400 ft above where the climb began. */
export interface ChangedCondition {
  op: 'changed';
  tol: number;
  other?: string;
  field: string;
  value: number;
}

export interface ChartMarkLine {
  field?: string;
  t: number;
  label: string;
}

export interface ChartRefLine {
  field: string;
  value: number;
  label: string;
}

export interface ChartSample {
  t: number;
  values: Record<string, number | null>;
}

export interface CheckResult {
  id: string;
  label: string;
  expected: string;
  actual: string;
  status: CheckStatus;
  score?: number;
}

export type CheckScope = 'task' | 'hold';

export type CheckSpec = AtStepCheck | BandCheck | BandAbsCheck | ChangeCheck | ClosedCheck | DeviationCheck | DurationCheck | LeadsCheck | ManualCheck | MaxAbsCheck | MaxDiffCheck | MaxDurationCheck | MaxLossCheck | MaxRateCheck | OpposesCheck | OvershootCheck | RangeCheck | ReturnedCheck | SinkLoadCheck | SpreadCheck | StrayedCheck;

export type CheckStatus = 'pass' | 'fail' | 'not-checked' | 'manual' | 'noted';

export interface Checklist {
  id: string;
  title: string;
  summary: string;
  groups: ChecklistGroup[];
  source?: string;
  rules?: string[];
}

export interface ChecklistGroup {
  id: string;
  title: string;
  lists: ChecklistList[];
}

export interface ChecklistItem {
  item: string;
  action: string;
  detail?: string;
  note?: string;
  variants?: Record<string, ChecklistItemVariant | null>;
}

export interface ChecklistItemVariant {
  item?: string;
  action?: string;
}

export interface ChecklistList {
  id: string;
  title: string;
  items: ChecklistItem[];
  when?: string;
  why?: string;
}

export interface ChecklistVariant {
  id: string;
  label: string;
}

export interface ClearDataRequest {
  confirm: string;
}

export interface ClearDataResponse {
  deletedFlights: number;
  keptLiveFlight: boolean;
}

/** The stretch ends within the limit, in metres, of where it began: a circle or a square that closes. */
export interface ClosedCheck {
  type: 'closed';
  limit: number;
  ideal?: number;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface CompareEntry {
  label: string;
  id: string;
  score: number;
  tasks: Record<string, Record<string, SeriesPoint[]>>;
}

export interface Comparison {
  count: number;
  best?: number;
  median?: number;
  worst?: number;
  attempts: CompareEntry[];
}

export type ConditionSpec = AtMostCondition | AtLeastCondition | MagnitudeAtMostCondition | MagnitudeAtLeastCondition | MagnitudeNearCondition | ApartAtMostCondition | AwayAtMostCondition | AwayAtLeastCondition | BackWithinCondition | ChangedCondition | DropCondition | LostAtMostCondition | NearCondition | Past45Condition | RiseCondition | SteadyCondition | TraveledCondition | TurnedCondition | WithinCondition;

export interface ControlState {
  held: boolean;
  mine: boolean;
  holderName?: string;
}

export interface Course {
  stages: CourseStage[];
  intro?: string;
  later?: string;
  links?: CourseLink[];
  requirements?: CourseRequirement[];
  welcome?: CourseWelcome;
  practice: PracticeSkill[];
}

export interface CourseChecklists {
  title: string;
  lede: string;
  checklists: Checklist[];
  variants?: ChecklistVariant[];
}

export interface CourseCopy {
  place: string;
  version: number;
  title: string;
}

export interface CourseFolder {
  place: string;
  path: string;
  takesNew: boolean;
  exists: boolean;
  writable: boolean;
}

export interface CourseInstallResult {
  course: CourseManifest;
  installed: boolean;
  existing?: ExistingCourse;
  voiceKept?: number;
}

export interface CourseLink {
  label: string;
  url: string;
}

export interface CourseManifest {
  id: string;
  format: number;
  version: number;
  title: string;
  summary: string;
  author: string;
  aircraft: string;
  licence?: string;
  aircraftName?: string;
  lowFuelKg?: number;
  order?: number;
  unfinished?: boolean;
  clonedFrom?: CourseOrigin;
  defaultVoice?: string;
}

export interface CourseNext {
  title: string;
  text: string;
}

export interface CourseOrigin {
  id: string;
  version: number;
}

export interface CoursePage {
  title: string;
  blocks: PageBlock[];
  lede?: string;
}

export interface CourseRequirement {
  id: string;
  label: string;
  hours?: number;
  landings?: number;
  counts?: string;
  source?: string;
  note?: string;
}

export interface CourseRequirements {
  courseId: string;
  title: string;
  items: RequirementProgress[];
}

export interface CourseSection {
  id: string;
  title: string;
  summary: string;
  lessons: string[];
  theory: string[];
}

export interface CourseStage {
  number: number;
  title: string;
  summary: string;
  sections: CourseSection[];
}

export interface CourseSummary {
  manifest: CourseManifest;
  stages: number;
  lessons: number;
  done: number;
  place: string;
  duplicate?: CourseCopy;
  covered?: CourseCopy;
  completedAt?: string;
  mastery?: MasteryStanding;
}

export interface CourseTotal {
  courseId: string;
  title?: string;
  seconds: number;
}

export interface CourseVoiceChoice {
  id: string;
  label: string;
  state: string;
  default: boolean;
  sample: boolean;
  size?: number;
  lines?: number;
  removable?: boolean;
}

export interface CourseVoiceResponse {
  courseId: string;
  title: string;
  version: number;
  folder: string;
  voices: VoiceInfo[];
  voice?: string;
  writable: boolean;
  rule: string;
  maxBytes: number;
  lines: VoiceLine[];
  piper: PiperStatus;
}

export interface CourseWelcome {
  goal?: string;
  path?: string;
  after?: CourseNext[];
}

export interface CoursesResponse {
  active?: string;
  courses: CourseSummary[];
  refused: RefusedFolder[];
  folders: CourseFolder[];
  hidden: HiddenCourse[];
}

export interface DetectedRepeat {
  startS: number;
  endS: number;
  passed: boolean;
  score: number;
}

/** The field stays within the limit of where it started. */
export interface DeviationCheck {
  type: 'deviation';
  angle?: boolean;
  limit: number;
  ideal?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface DevicesResponse {
  open: boolean;
  urls: string[];
}

export interface DrillQuestion {
  q: string;
  a: string;
}

export interface DrillStanding {
  exerciseId: string;
  partId: string;
  best?: number;
  bestAt?: string;
  tries: number;
  form?: number;
  latest?: number;
  history: DrillTry[];
}

export interface DrillTry {
  score: number;
  at: string;
}

/** The field has dropped by at least the value since the step began. */
export interface DropCondition {
  op: 'drop';
  field: string;
  value: number;
}

/** The established stretch lasted at least the limit, in seconds. */
export interface DurationCheck {
  type: 'duration';
  limit: number;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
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

export interface ErrorResponse {
  error: string;
}

export interface ExamAnswers {
  version: number;
  chosen: Record<string, string[]>;
  seconds?: Record<string, number>;
}

export interface ExamPaper {
  id: string;
  title: string;
  version: number;
  passPercent: number;
  questions: PaperQuestion[];
  intro?: string;
}

export interface ExamResult {
  examId: string;
  version: number;
  correct: number;
  total: number;
  percent: number;
  passPercent: number;
  passed: boolean;
  questions: QuestionResult[];
  topics: TopicResult[];
  seconds?: number;
}

export interface ExamStanding {
  paper: ExamPaper;
  passed: boolean;
  sittings: SittingSummary[];
}

export interface ExerciseSpec {
  exerciseId: string;
  syllabusVersion: number;
  aircraft: string;
  focus: FocusField[];
  setUp?: SetUpSpec;
  weather?: WeatherSpec;
  startPlace?: StartPlaceSpec;
  alternativeOf?: string;
  variant?: string;
  entry?: string;
  tasks: TaskSpec[];
  parts?: PartSpec[];
  noLadder?: boolean;
  unaided?: boolean;
  allowGround?: boolean;
}

export interface ExistingCourse {
  place: string;
  version?: number;
  title?: string;
}

export interface FailureResultMessage {
  ok: boolean;
  note: string;
}

export interface FailureSpec {
  systems: SimSystem[];
  step: string;
  afterSeconds?: number;
  upToSeconds?: number;
}

export interface FieldInfo {
  name: string;
  label: string;
  unit: string;
  digits?: number;
  kind?: string;
}

export interface Figure {
  id: string;
  label: string;
  value: string;
  note?: string;
  source?: string;
}

export interface FigureKey {
  color: string;
  label: string;
}

export interface FocusField {
  field: string;
  label: string;
  unit: string;
}

export interface GoalStatus {
  field: string;
  op: string;
  value: number;
  tol?: number;
  actual?: number;
  met: boolean;
  aim?: boolean;
  throughout?: boolean;
}

export interface GradeResult {
  exerciseId: string;
  syllabusVersion: number;
  graderVersion: string;
  strictness: string;
  multipliers: Record<string, number>;
  passed: boolean;
  score: number;
  integrity: Integrity;
  tasks: TaskResult[];
  tries?: TryResult[];
  slips?: boolean;
  parts?: PartResult[];
  level?: number;
}

export interface GuideStep {
  after: string;
  say: string;
  phase?: string;
  goals?: string[];
}

export interface HiddenCourse {
  id: string;
  place: string;
  title?: string;
  version?: number;
}

export interface HiddenRequest {
  hidden: boolean;
}

export interface HostInfo {
  canQuit: boolean;
}

export interface IdResponse {
  id: string;
}

export interface ImagePoint {
  x: number;
  y: number;
  labelX: number;
  labelY: number;
  title: string;
  lines?: string[];
}

export interface InstructorNote {
  text: string;
  source: string;
}

export interface Integrity {
  valid: boolean;
  issues: string[];
  notes?: string[];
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

export interface LastTry {
  partId: string;
  level: number;
  passed: boolean;
  score: number;
  missed: Missed[];
  noted?: boolean;
}

/** The field starts to move only after the maneuver began: airspeed follows pitch, not the other way round. */
export interface LeadsCheck {
  type: 'leads';
  field: string;
  sign?: number;
  moveDelta: number;
  movedLabel?: string;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface LessonContext {
  text: string;
  readMore: ReadMore[];
}

export interface LessonDoneRequest {
  done: boolean;
  at?: string;
}

export interface LessonInBrief {
  do: string;
  feel: string;
  why: string;
}

export type LessonKind = 'effect' | 'maneuver' | 'ground' | 'drill' | 'study' | 'milestone';

export interface LessonMilestone {
  canDo: string[];
}

export interface LessonStudy {
  source: string;
  title: string;
  links: StudyLink[];
  lookFor: string[];
  then: string[];
  lookForTitle?: string;
}

export interface LineSource {
  kind: string;
  from?: string;
}

export interface LiveAttempt {
  id: string;
  courseId: string;
  exerciseId: string;
  elapsedS: number;
  tryNumber: number;
  done: boolean;
  autoEnd: boolean;
  autoEndInS?: number;
  grade?: GradeResult;
  guide?: TaskGuide[];
  partId: string;
  parts: LivePart[];
  level?: number;
  drillScores?: number[];
  last?: LastTry;
  passedLevel?: number;
  help?: boolean;
}

export interface LivePart {
  partId: string;
  tries: number;
  passed: boolean;
  score?: number;
  bestLevel?: number;
}

export interface LiveState {
  connected: boolean;
  flightId?: string;
  aircraft?: string;
  simTimeS?: number;
  airspeedKt?: number;
  pitchDeg?: number;
  bankDeg?: number;
  verticalSpeedFpm?: number;
  airportIdent?: string;
  runwayName?: string;
  centerlineOffsetM?: number;
  fuelKg?: number;
  onGround?: boolean;
  setUp?: SetUpResultMessage;
  weather?: WeatherResultMessage;
  failure?: FailureResultMessage;
  startFlight?: StartFlightResultMessage;
  attempt?: LiveAttempt;
  prompts?: Prompt[];
  press?: number;
  studentVersion?: number;
  control?: ControlState;
}

export interface LogEntry {
  id: string;
  courseId: string;
  exerciseId: string;
  lesson?: string;
  passed: boolean;
  aircraft: string;
  startWallMs: number;
  departure?: string;
  arrival?: string;
  seconds: number;
  airborneSeconds: number;
  landings: number;
  pausedSeconds: number;
  acceleratedSeconds: number;
  endedInAir: boolean;
  hidden: boolean;
  flightId: string;
  flightSeconds: number;
  solo?: boolean;
}

export interface LogTotals {
  seconds: number;
  airborneSeconds: number;
  landings: number;
  flights: number;
  airports: number;
  perAircraft: AircraftTotal[];
  perCourse: CourseTotal[];
}

export interface Logbook {
  entries: LogEntry[];
  totals: LogTotals;
  requirements: RequirementProgress[];
  perCourse: CourseRequirements[];
}

/** The field is no more than the value below where it was when the step began: altitude lost in a recovery. */
export interface LostAtMostCondition {
  op: 'lost<=';
  field: string;
  value: number;
}

/** The field is at least the value, either side of zero. */
export interface MagnitudeAtLeastCondition {
  op: 'abs>=';
  field: string;
  value: number;
}

/** The field is within the value of zero. */
export interface MagnitudeAtMostCondition {
  op: 'abs<=';
  field: string;
  value: number;
}

/** The field is within the tolerance of the value, either side of zero: a bank of 30° left or right. */
export interface MagnitudeNearCondition {
  op: 'absnear';
  tol: number;
  field: string;
  value: number;
}

/** Can't be measured: the student answers yes or no in the debrief. */
export interface ManualCheck {
  type: 'manual';
  text?: string;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface Mark {
  kind: MarkKind;
  try: number;
  taskId: string;
  itemId: string;
  value: boolean;
}

export type MarkKind = 'waiver' | 'manual' | 'observation';

export interface MarkSummary {
  passed: boolean;
  waivedCount: number;
  taskPassed: Record<string, boolean>;
  tries?: MarkSummary[];
  partsPassed?: string[];
}

export interface MarksResponse {
  marks: Mark[];
  summary: MarkSummary;
}

export interface MasteryStanding {
  level: number;
  captain: boolean;
}

/** The field stays under the limit, either side of zero. */
export interface MaxAbsCheck {
  type: 'maxAbs';
  percent?: boolean;
  limit: number;
  ideal?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

/** The field and the one named in 'other' stay within the limit of each other. Both are ratios, shown as percent: two toe brakes pressed evenly. */
export interface MaxDiffCheck {
  type: 'maxDiff';
  other: string;
  limit: number;
  ideal?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

/** The stretch took no longer than the limit, in seconds: a firm stop. */
export interface MaxDurationCheck {
  type: 'maxDuration';
  limit: number;
  ideal?: number;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

/** The field drops no more than the limit below its first reading: altitude lost in a stall recovery. */
export interface MaxLossCheck {
  type: 'maxLoss';
  limit: number;
  ideal?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

/** The field changes no faster than the limit per second. With a gate field, only while the student is moving that control, so a gust isn't blamed on them. */
export interface MaxRateCheck {
  type: 'maxRate';
  gateField?: string;
  gateRate?: number;
  limit: number;
  ideal?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface Missed {
  task: string;
  label: string;
  expected?: string;
  actual?: string;
}

/** The field is within the tolerance of the value. */
export interface NearCondition {
  op: 'near';
  tol: number;
  field: string;
  value: number;
}

export interface NewTryRequest {
  partId?: string;
}

export interface NoticeSpec {
  id: string;
  text: string;
  check: string;
}

/** During at least 'min' movements of the gate field, the field swings the opposite way by at least the target: adverse yaw in a roll. */
export interface OpposesCheck {
  type: 'opposes';
  gateField: string;
  gateRate?: number;
  target?: number;
  min?: number;
  endField?: string;
  endMin?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface OptionResult {
  id: string;
  text: string;
  correct: boolean;
  chosen: boolean;
}

/** The field goes no more than the limit past a target, on the side given by beyond (1 above, -1 below): a bank or an altitude overshot. With abs, either side of zero; with relativeTo, the target is a change since that step was completed. */
export interface OvershootCheck {
  type: 'overshoot';
  target: number;
  beyond: number;
  abs?: boolean;
  relativeTo?: string;
  limit: number;
  ideal?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface PageBlock {
  type: string;
  id?: string;
  title?: string;
  text?: string;
  items?: string[];
  note?: string;
  columns?: string[];
  rows?: string[][];
  src?: string;
  alt?: string;
  caption?: string;
  width?: number;
  height?: number;
  points?: ImagePoint[];
  tape?: SpeedTape;
  figures?: Figure[];
}

export interface PaperOption {
  id: string;
  text: string;
}

export interface PaperQuestion {
  id: string;
  text: string;
  multiple: boolean;
  options: PaperOption[];
  topic?: string;
}

export interface PartBrief {
  do: string;
  feel: string;
  why: string;
}

export interface PartResult {
  partId: string;
  bestTry?: number;
  passed: boolean;
  score: number;
  tries: number;
}

export interface PartSpec {
  id: string;
  title: string;
  entry?: string;
  tasks: string[];
  brief?: PartBrief;
  caution?: string;
  setUp?: SetUpSpec;
  weather?: WeatherSpec;
}

/** The aircraft is at or behind the 45° line from the runway threshold: as far behind it as it is out to the side, times the value. */
export interface Past45Condition {
  op: 'past45';
  other?: string;
  field: string;
  value: number;
}

export interface PiperStatus {
  available: boolean;
  piper?: string;
  model?: string;
  encoder?: string;
  problem?: string;
}

export interface PlacedLesson {
  stage: number;
  code: string;
  section: string;
  id: string;
  kind: LessonKind;
  title: string;
  tagline: string;
  briefing: string;
  setup: string[];
  trials?: Trial[];
  sections?: ProcedureSection[];
  standards: string[];
  targets: string[];
  theory: string[];
  instructorNotes?: InstructorNote[];
  commonMistakes?: string[];
  diagram?: string;
  drill?: DrillQuestion[];
  incomplete?: string;
  context: LessonContext;
  inBrief?: LessonInBrief;
  study?: LessonStudy;
  milestone?: LessonMilestone;
  exam?: string;
  solo?: boolean;
}

export interface PracticeSkill {
  id: string;
  title: string;
  summary: string;
  lessons: string[];
}

export interface ProblemReportRequest {
  description: string;
  attemptId?: string;
  page?: string;
}

export interface ProcedureSection {
  steps: string[];
  title?: string;
  intro?: string;
}

export interface ProfileSettings {
  active: string;
  profiles: StrictnessProfile[];
  hardcore?: boolean;
}

export interface Prompt {
  number: number;
  text: string;
  press: number;
  inFull?: boolean;
  cue?: boolean;
}

export interface QuestionResult {
  id: string;
  text: string;
  multiple: boolean;
  answered: boolean;
  correct: boolean;
  options: OptionResult[];
  topic?: string;
  why?: string;
  seconds?: number;
}

/** Every reading of the field is between min and max. Without a max, every reading is at least min. */
export interface RangeCheck {
  type: 'range';
  min: number;
  max?: number;
  percent?: boolean;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface ReadMore {
  label: string;
  url: string;
}

export interface RefusedFolder {
  folder: string;
  problem: string;
  place: string;
}

export interface ReplaySample {
  simTimeS: number;
  latitudeDeg: number;
  longitudeDeg: number;
  altitudeFtMsl: number;
  heightFtAgl?: number;
  heightAboveRunwayFt?: number;
  pitchDeg?: number;
  bankDeg?: number;
  headingDegTrue?: number;
  airspeedKt?: number;
  groundSpeedKt?: number;
  verticalSpeedFpm?: number;
  throttleRatio?: number;
  flapRatio?: number;
  engineRpm?: number;
  slipDeg?: number;
  loadFactorG?: number;
  onGround?: boolean;
  runwayName?: string;
  centerlineOffsetM?: number;
  runwayAlongM?: number;
  runwayLengthM?: number;
  glidepathDeg?: number;
  liftN?: number;
  dragN?: number;
  sideForceN?: number;
  thrustN?: number;
  totalWeightKg?: number;
  alphaDeg?: number;
  betaDeg?: number;
  flapDeployedRatio?: number;
  elevatorDeg?: number;
  aileronDeg?: number;
  rudderDeg?: number;
  windVectorXMs?: number;
  windVectorZMs?: number;
  windUpMs?: number;
  outsideAirTempC?: number;
  qnhHpa?: number;
  visibilitySm?: number;
  cloudBase1FtMsl?: number;
  cloudBase2FtMsl?: number;
  cloudBase3FtMsl?: number;
  cloudCover1?: number;
  cloudCover2?: number;
  cloudCover3?: number;
  rain?: number;
}

export interface ReportChoices {
  sendsTo?: string;
  recordings: ReportableRecording[];
}

export interface ReportSent {
  id: string;
}

export interface ReportableRecording {
  id: string;
  courseId: string;
  exerciseId: string;
  title?: string;
  startedAt: string;
  running: boolean;
}

export interface RequirementProgress {
  id: string;
  label: string;
  unit: string;
  required: number;
  done: number;
  source?: string;
  note?: string;
}

export interface ResumeRequest {
  partId: string;
  autoEnd?: boolean;
  cues?: boolean;
  allowFailures?: boolean;
  climb?: boolean;
}

/** The task was flown to its end before the recording stopped. */
export interface ReturnedCheck {
  type: 'returned';
  text?: string;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

/** The field has risen by at least the value since the step began. */
export interface RiseCondition {
  op: 'rise';
  field: string;
  value: number;
}

/** Ordered steps, each done when its conditions have held for a time. */
export interface SequencePattern {
  kind: 'sequence';
  steps: StepSpec[];
}

export interface SeriesPoint {
  t: number;
  v: number;
}

export interface SetUpResultMessage {
  ok: boolean;
  note: string;
}

export interface SetUpSpec {
  heightAglFt: number;
  airspeedKt: number;
  pitchDeg: number;
  elevatorTrim: number;
  flapRatio: number;
  place?: string;
  distanceNm?: number;
  aimPointM?: number;
}

export interface ShapeInfo {
  name: string;
  parameters: KindParameter[];
}

export type SimSystem = 'engine' | 'engine-fire' | 'fuel-blockage' | 'magneto-left' | 'magneto-right' | 'pitot-tube' | 'static-port' | 'vacuum-pump' | 'alternator' | 'battery' | 'airspeed-indicator' | 'attitude-indicator' | 'altimeter' | 'vertical-speed-indicator' | 'heading-indicator' | 'turn-coordinator' | 'flaps' | 'elevator-trim' | 'com1' | 'wind-shear';

/** The load factor a touchdown at the sink rate read would give, estimated from the gear's design point (designSinkFpm at designLoad). Shown, never graded. */
export interface SinkLoadCheck {
  type: 'sinkLoad';
  designSinkFpm: number;
  designLoad: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface SittingDetail {
  id: string;
  takenAt: string;
  result: ExamResult;
}

export interface SittingSummary {
  id: string;
  takenAt: string;
  version: number;
  correct: number;
  total: number;
  percent: number;
  passed: boolean;
  seconds?: number;
}

export interface SkillStanding {
  skillId: string;
  score: number;
  drills: DrillStanding[];
  form: number;
}

export interface SkipStepRequest {
  taskId: string;
  stepId: string;
}

export interface SpeedArc {
  label: string;
  from: number;
  to: number;
  tone: string;
}

export interface SpeedMark {
  label: string;
  knots: number;
}

export interface SpeedTape {
  min: number;
  max: number;
  arcs: SpeedArc[];
  neverExceed: number;
  marks: SpeedMark[];
}

/** The field moves less than the limit between its lowest and highest reading. Without a unit it is a ratio, shown as percent. */
export interface SpreadCheck {
  type: 'spread';
  limit: number;
  ideal?: number;
  field: string;
  unit?: string;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface StartAttemptRequest {
  autoEnd?: boolean;
  partId?: string;
  cues?: boolean;
  level?: number;
  allowFailures?: boolean;
  climb?: boolean;
}

export interface StartFlightResultMessage {
  ok: boolean;
  note: string;
}

export interface StartPlaceSpec {
  name: string;
  latitudeDeg: number;
  longitudeDeg: number;
  headingDegTrue: number;
}

/** The field stays within the value of where it was when the step's other conditions began to hold. If it wanders, the hold time starts again. */
export interface SteadyCondition {
  op: 'steady';
  field: string;
  value: number;
}

export interface StepGrace {
  seconds: number;
  within: ConditionSpec[];
}

export interface StepProgress {
  stepId: string;
  heldS: number;
  holdSeconds: number;
  elapsedS: number;
  minSeconds?: number;
  goals: GoalStatus[];
  ahead?: boolean;
}

export interface StepSpec {
  id: string;
  text: string;
  conditions: ConditionSpec[];
  holdSeconds: number;
  manual?: boolean;
  confirm?: boolean;
  measure?: boolean;
  announce?: ConditionSpec[];
  until?: ConditionSpec[];
  aims?: ConditionSpec[];
  minSeconds?: number;
  grace?: StepGrace;
}

/** The aircraft stays within the limit, in metres, of where the stretch began: the space a turn on the ground takes. */
export interface StrayedCheck {
  type: 'strayed';
  limit: number;
  ideal?: number;
  scope?: CheckScope;
  step?: string;
  fromStep?: string;
  where?: ConditionSpec[];
  first?: boolean;
  id: string;
  label: string;
  category?: string;
  info?: boolean;
  relaxed?: Record<string, number>;
}

export interface StrictnessProfile {
  id: string;
  name: string;
  multipliers: Record<string, number>;
}

export interface StudentPreferences {
  lockLessons?: boolean;
  welcomed?: boolean;
  autoEnd?: boolean;
  firstFlightGuideSeen?: boolean;
  cues?: boolean;
  hideMastery?: boolean;
  activeCourse?: string;
  pilotName?: string;
}

export interface StudentState {
  course?: string;
  done: Record<string, string>;
  preferences: StudentPreferences;
}

export interface StudyLink {
  label: string;
  url: string;
  note?: string;
}

export interface SyllabusResponse {
  manifest: CourseManifest;
  course: Course;
  lessons: PlacedLesson[];
  practice: PlacedLesson[];
  exercises: ExerciseSpec[];
  checklists?: CourseChecklists;
  reference?: CoursePage;
  theory?: TheoryTopic[];
}

export interface TaskGuide {
  taskId: string;
  current: number;
  complete: boolean;
}

export type TaskPattern = SequencePattern;

export type TaskProgress = 'not-performed' | 'unfinished' | 'complete';

export interface TaskResult {
  taskId: string;
  status: TaskProgress;
  passed: boolean;
  score: number;
  startS?: number;
  endS?: number;
  milestones: string[];
  refs: ChartRefLine[];
  marks: ChartMarkLine[];
  checks: CheckResult[];
  current?: StepProgress;
  lapses?: number;
  startsInS?: number;
}

export interface TaskSpec {
  id: string;
  title: string;
  how: string[];
  notice: NoticeSpec[];
  guide: GuideStep[];
  pattern: TaskPattern;
  checks: CheckSpec[];
  throughout?: ConditionSpec[];
  charts?: string[];
  failures?: FailureSpec[];
  opening?: boolean;
}

export interface TheoryFigure {
  src: string;
  alt: string;
  caption: string;
  key?: FigureKey[];
}

export interface TheoryPoint {
  text: string;
  sub?: string[];
}

export interface TheorySection {
  title: string;
  points: TheoryPoint[];
}

export interface TheoryTopic {
  id: string;
  title: string;
  tagline: string;
  points: TheoryPoint[];
  additional?: boolean;
  figure?: TheoryFigure;
  sections?: TheorySection[];
  links?: CourseLink[];
}

export interface TopicResult {
  topic: string;
  correct: number;
  total: number;
}

/** The aircraft is at least the value, in nautical miles, from where it was when the step began or when the step named in 'other' ended. The field is latitudeDeg. */
export interface TraveledCondition {
  op: 'traveled';
  other?: string;
  field: string;
  value: number;
}

export interface Trial {
  change: string;
  watch: string;
  tip?: string;
}

export interface TryResult {
  number: number;
  startS: number;
  endS: number;
  grade: GradeResult;
  possibleRepeats: DetectedRepeat[];
  partId?: string;
}

/** The heading has changed by the value in degrees (negative is left), within the tolerance, since the step began or since the step named in 'other' ended. */
export interface TurnedCondition {
  op: 'turned';
  tol?: number;
  other?: string;
  field: string;
  value: number;
}

export interface VoiceInfo {
  id: string;
  label: string;
}

export interface VoiceInstallResult {
  voiceId: string;
  lines: number;
}

export interface VoiceLine {
  text: string;
  file: string;
  engine: boolean;
  source: LineSource;
}

export interface VoicingState {
  courseId?: string;
  running: boolean;
  total: number;
  done: number;
  message?: string;
  failed?: boolean;
}

export interface WeatherResultMessage {
  ok: boolean;
  note: string;
}

export interface WeatherSpec {
  windKt?: number;
  windFromDeg?: number;
  turbulence?: number;
  windFromRunwayDeg?: number;
  cloud?: boolean;
}

/** The field is within the value of where it was when the step began. */
export interface WithinCondition {
  op: 'within';
  field: string;
  value: number;
}

export interface XPlaneFolderRequest {
  path?: string;
}

export interface XPlaneFolderStatus {
  path?: string;
  airports: number;
  loading: boolean;
}
