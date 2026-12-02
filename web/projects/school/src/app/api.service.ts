import { Injectable } from '@angular/core';
import {
  AttemptDetail,
  AttemptSummary,
  BackupRestored,
  BackupSizes,
  CatalogResponse,
  ClearDataResponse,
  Comparison,
  CourseInstallResult,
  CourseVoiceResponse,
  CoursesResponse,
  EngineInfo,
  DevicesResponse,
  HostInfo,
  ExamAnswers,
  ExamStanding,
  IdResponse,
  LiveState,
  MasteryStanding,
  Logbook,
  Mark,
  MarksResponse,
  ProblemReportRequest,
  ProfileSettings,
  ReportChoices,
  ReportSent,
  ReplaySample,
  SeriesPoint,
  ResumeRequest,
  SkillStanding,
  StartAttemptRequest,
  StudentPreferences,
  StudentState,
  VoiceInfo,
  CourseVoiceChoice,
  VoiceInstallResult,
  VoicingState,
  SyllabusResponse,
  SittingDetail,
  XPlaneFolderStatus,
} from './api/contracts';

export * from './api/contracts';

const SET_UP_POLL_MS = 250;
// A new flight takes X-Plane far longer than moving the aircraft does.
const START_PLACE_POLLS = 600;
const SET_UP_POLLS = 60;
/** Longer than the connector waits for X-Plane to bring in cloud, on every one of its attempts. */
const WEATHER_POLLS = 4 * 60 * 4;
/** The sim needs a moment to settle after the aircraft is placed, before a recording starts. */
const SET_UP_SETTLE_MS = 1500;

const wait = (ms: number) => new Promise((resolve) => setTimeout(resolve, ms));

/** Resolves to undefined for a 204. Throws with the server's message, which is written for the student. */
async function send<T>(url: string, init?: RequestInit): Promise<T> {
  const response = await fetch(url, init);
  if (!response.ok) {
    const body = await response.json().catch(() => null);
    throw new Error(body?.error ?? `Request failed (${response.status}).`);
  }
  return (response.status === 204 ? undefined : await response.json()) as T;
}

function sendJson<T>(method: 'POST' | 'PUT', url: string, body?: unknown): Promise<T> {
  return send(url, {
    method,
    headers: { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
}

const forPart = (partId?: string) => (partId ? `?part=${encodeURIComponent(partId)}` : '');

@Injectable({ providedIn: 'root' })
export class ApiService {
  /** The course on show: scopes every call about lessons, exercises, and exams. Set once before the first page; changing it means reloading the app. Null when no course is installed. */
  courseId: string | null = null;

  private get course(): string {
    return `/api/courses/${this.courseId}`;
  }

  courses = () => send<CoursesResponse>('/api/courses');
  /** Without replace, an installed course of the same id is left alone and the answer says what is there. */
  installCourse = (archive: Blob, replace = false) =>
    send<CourseInstallResult>(`/api/courses?replace=${replace}`, { method: 'POST', headers: { 'Content-Type': 'application/zip' }, body: archive });
  /** Recordings and progress are kept. place says which copy when both course folders hold the course. */
  removeCourse = (courseId: string, place?: string) => send<void>(`/api/courses/${encodeURIComponent(courseId)}${place ? `?place=${place}` : ''}`, { method: 'DELETE' });
  courseArchiveUrl = (courseId: string, place?: string) => `/api/courses/${encodeURIComponent(courseId)}/archive${place ? `?place=${place}` : ''}`;
  /** For a course added to or removed from the folders by hand. */
  rescanCourses = () => send<void>('/api/courses/rescan', { method: 'POST' });
  showCourse = (courseId: string) => send<void>(`/api/courses/${encodeURIComponent(courseId)}/show`, { method: 'POST' });
  /** The catalog as the school last read it (cached). */
  catalog = () => send<CatalogResponse>('/api/catalog');
  /** Has the school ask the catalog itself again. */
  refreshCatalog = () => send<CatalogResponse>('/api/catalog/refresh', { method: 'POST' });
  /** Only the course is named: the school resolves the address and the checksum. */
  installFromCatalog = (courseId: string) => send<CourseInstallResult>(`/api/catalog/${encodeURIComponent(courseId)}/install`, { method: 'POST' });
  engine = () => send<EngineInfo>('/api/engine');
  syllabus = () => send<SyllabusResponse>(`${this.course}/syllabus`);
  live = () => send<LiveState>('/api/live');
  practice = () => send<SkillStanding[]>(`${this.course}/practice`);

  /** By exercise id. Lessons never passed by a recording are left out. */
  mastery = () => send<Record<string, MasteryStanding>>(`${this.course}/mastery`);
  startAttempt = (exerciseId: string, request: StartAttemptRequest) => sendJson<IdResponse>('POST', `${this.course}/exercises/${exerciseId}/attempts`, request);
  finishAttempt = (id: string) => sendJson<void>('POST', `/api/attempts/${id}/finish`);
  discardAttempt = (id: string) => sendJson<void>('POST', `/api/attempts/${id}/discard`);
  deleteAttempt = (id: string) => send<void>(`/api/attempts/${id}`, { method: 'DELETE' });
  resumeAttempt = (id: string, request: ResumeRequest) => sendJson<IdResponse>('POST', `/api/attempts/${id}/resume`, request);
  newTry = (id: string, partId?: string) => sendJson<void>('POST', `/api/attempts/${id}/new-try`, { partId });
  setAutoEnd = (id: string, enabled: boolean) => sendJson<void>('POST', `/api/attempts/${id}/auto-end`, { enabled });
  setHelp = (id: string, enabled: boolean) => sendJson<void>('POST', `/api/attempts/${id}/help`, { enabled });
  skipStep = (id: string, taskId: string, stepId: string) => sendJson<void>('POST', `/api/attempts/${id}/skip-step`, { taskId, stepId });
  regrade = (id: string) => sendJson<void>('POST', `/api/attempts/${id}/regrade`);
  setMark = (id: string, mark: Mark) => sendJson<MarksResponse>('PUT', `/api/attempts/${id}/marks`, mark);

  attempts = (exerciseId: string) => send<AttemptSummary[]>(`${this.course}/exercises/${exerciseId}/attempts`);
  compare = (exerciseId: string) => send<Comparison>(`${this.course}/exercises/${exerciseId}/compare`);
  attempt = (id: string) => send<AttemptDetail>(`/api/attempts/${id}`);
  replay = (id: string) => send<ReplaySample[]>(`/api/attempts/${id}/replay`);
  series = (id: string, field: string) => send<SeriesPoint[]>(`/api/attempts/${id}/series?field=${encodeURIComponent(field)}`);

  /** Resolves once the connector reports the aircraft placed, so a recording never includes the move. */
  async setUpAndWait(exerciseId: string, partId?: string): Promise<void> {
    await sendJson<void>('POST', `${this.course}/exercises/${exerciseId}/setup${forPart(partId)}`);
    for (let i = 0; i < SET_UP_POLLS; i++) {
      await wait(SET_UP_POLL_MS);
      const result = (await this.live()).setUp;
      if (result?.ok === false) throw new Error(result.note);
      if (result?.ok) {
        await wait(SET_UP_SETTLE_MS);
        return;
      }
    }
    throw new Error('The aircraft could not be set up in time.');
  }

  /** Resolves once the connector reports the weather set. The aircraft is not touched. */
  async setWeatherAndWait(exerciseId: string, partId?: string): Promise<void> {
    await sendJson<void>('POST', `${this.course}/exercises/${exerciseId}/weather${forPart(partId)}`);
    for (let i = 0; i < WEATHER_POLLS; i++) {
      await wait(SET_UP_POLL_MS);
      const result = (await this.live()).weather;
      if (result?.ok === false) throw new Error(result.note);
      if (result?.ok) return;
    }
    throw new Error('The weather could not be set in time.');
  }

  /**
   * Resolves once the connector reports the new flight started, or once X-Plane has let go of the connection to load it.
   * Sent only with the student's word: the flight they have is replaced.
   */
  async startAtPlaceAndWait(exerciseId: string): Promise<void> {
    await sendJson<void>('POST', `${this.course}/exercises/${exerciseId}/start-place`, { confirmed: true });
    for (let i = 0; i < START_PLACE_POLLS; i++) {
      await wait(SET_UP_POLL_MS);
      const state = await this.live();
      if (state.startFlight?.ok === false) throw new Error(state.startFlight.note);
      if (state.startFlight?.ok || !state.connected) return;
    }
    throw new Error('X-Plane did not report the new flight in time.');
  }

  logbook = () => send<Logbook>('/api/logbook');
  setLogHidden = (id: string, hidden: boolean) => sendJson<void>('POST', `/api/logbook/${id}/hidden`, { hidden });
  clearAllData = () => sendJson<ClearDataResponse>('POST', '/api/data/clear', { confirm: 'DELETE' });
  backupSizes = () => send<BackupSizes>('/api/backup');
  /** Without replays, the flights' telemetry is left out. */
  backupUrl = (replays: boolean) => `/api/backup/file?replays=${replays}`;
  reportChoices = () => send<ReportChoices>('/api/reports');
  /** Sends the report to where the school's settings say. Refused with a sentence for the student when it can't be. */
  sendProblemReport = (request: ProblemReportRequest) => sendJson<ReportSent>('POST', '/api/reports/send', request);
  /** The report as a file to save: nothing of it is kept by the school. */
  problemReport = async (request: ProblemReportRequest): Promise<{ archive: Blob; name: string }> => {
    const response = await fetch('/api/reports', { method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(request) });
    if (!response.ok) throw new Error((await response.json().catch(() => null))?.error ?? `Request failed (${response.status}).`);
    const name = /filename="?([^";]+)/.exec(response.headers.get('Content-Disposition') ?? '')?.[1] ?? 'positiverate-report.zip';
    return { archive: await response.blob(), name };
  };
  /** The data it replaces is kept aside as a backup. */
  restoreBackup = (backup: Blob) =>
    send<BackupRestored>('/api/backup', { method: 'POST', headers: { 'Content-Type': 'application/zip' }, body: backup });
  profile = () => send<ProfileSettings>('/api/profile');
  saveProfile = (settings: ProfileSettings) => sendJson<ProfileSettings>('PUT', '/api/profile', settings);
  resetProfile = () => sendJson<ProfileSettings>('POST', '/api/profile/reset');
  xplaneFolder = () => send<XPlaneFolderStatus>('/api/connector/xplane-folder');
  setXPlaneFolder = (path: string) => sendJson<XPlaneFolderStatus>('PUT', '/api/connector/xplane-folder', { path });

  student = () => send<StudentState>('/api/student');
  /** `at` backdates a lesson done earlier. */
  setLessonDone = (lessonId: string, done: boolean, at?: string) => sendJson<StudentState>('PUT', `${this.course}/lessons/${lessonId}`, { done, at });
  savePreferences = (preferences: StudentPreferences) => sendJson<StudentState>('PUT', '/api/student/preferences', preferences);
  exam = (examId: string) => send<ExamStanding>(`${this.course}/exams/${examId}`);
  /** A pass also marks the exam's lesson as done. */
  sitExam = (examId: string, answers: ExamAnswers) => sendJson<SittingDetail>('POST', `${this.course}/exams/${examId}/sittings`, answers);
  examSitting = (sittingId: string) => send<SittingDetail>(`/api/exams/sittings/${sittingId}`);
  takeControl = () => sendJson<void>('POST', '/api/control/take');
  releaseControl = () => sendJson<void>('POST', '/api/control/release');
  devices = () => send<DevicesResponse>('/api/devices');
  /** Absent when the server is not the program on this computer that runs the school. */
  host = () => send<HostInfo>('/api/host');
  quit = () => send<void>('/api/host/quit', { method: 'POST' });

  /** Only the voices the course carries. */
  voices = (courseId: string | null | undefined = this.courseId) => send<VoiceInfo[]>(`/api/speech/voices${courseId ? `?course=${encodeURIComponent(courseId)}` : ''}`);
  /** Every voice the course can be heard in: installed, downloadable, and the synthetic one. */
  courseVoices = (courseId: string) => send<CourseVoiceChoice[]>(`/api/courses/${encodeURIComponent(courseId)}/voices`);
  voiceSampleUrl = (courseId: string, voiceId: string) => `/api/courses/${encodeURIComponent(courseId)}/voices/${encodeURIComponent(voiceId)}/sample`;
  installVoice = (courseId: string, voiceId: string) =>
    send<VoiceInstallResult>(`/api/catalog/${encodeURIComponent(courseId)}/voices/${encodeURIComponent(voiceId)}/install`, { method: 'POST' });
  /** Its sample stays. */
  removeVoice = (courseId: string, voiceId: string) =>
    send<void>(`/api/courses/${encodeURIComponent(courseId)}/voices/${encodeURIComponent(voiceId)}`, { method: 'DELETE' });
  /**
   * The line is said by the voice asked for where the course carries it (else by the course's first voice),
   * and by the fallback audio where that voice lacks the line.
   * @param courseId Defaults to the course on show. Null is no course.
   */
  speechUrl = (text: string, voiceId?: string | null, courseId: string | null | undefined = this.courseId) =>
    `/api/speech?text=${encodeURIComponent(text)}${voiceId ? `&voice=${encodeURIComponent(voiceId)}` : ''}${courseId ? `&course=${encodeURIComponent(courseId)}` : ''}`;

  /** Also read by scripts: each line with its file name and where its sound comes from. */
  courseVoiceUrl = (courseId: string) => `/api/courses/${encodeURIComponent(courseId)}/voice`;
  /**
   * find has the school look for Piper again.
   * exact answers for the voice asked for even when the course doesn't have it yet (a voice about to be begun).
   */
  courseVoice = (courseId: string, voiceId?: string | null, find = false, exact = false) =>
    send<CourseVoiceResponse>(`${this.courseVoiceUrl(courseId)}?find=${find}&exact=${exact}${voiceId ? `&voice=${encodeURIComponent(voiceId)}` : ''}`);
  /** Begins the voice when the course doesn't have it yet. */
  addLineAudio = (courseId: string, voiceId: string, spoken: string, audio: Blob) =>
    send<void>(`${this.courseVoiceUrl(courseId)}/line?voice=${encodeURIComponent(voiceId)}&text=${encodeURIComponent(spoken)}`, { method: 'PUT', headers: { 'Content-Type': 'audio/mpeg' }, body: audio });
  /** The line is then said by the fallback. */
  removeLineAudio = (courseId: string, voiceId: string, spoken: string) =>
    send<void>(`${this.courseVoiceUrl(courseId)}/line?voice=${encodeURIComponent(voiceId)}&text=${encodeURIComponent(spoken)}`, { method: 'DELETE' });
  /** Speaks the lines that have no audio at all. */
  voiceWithPiper = (courseId: string) => send<VoicingState>(`${this.courseVoiceUrl(courseId)}/piper`, { method: 'POST' });
  voicing = () => send<VoicingState>('/api/voicing');
  stopVoicing = () => send<VoicingState>('/api/voicing', { method: 'DELETE' });
}
