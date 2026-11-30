import { Injectable, inject } from '@angular/core';
import { AUTHORING_HOST } from './authoring-host';
import { AppliedPreset } from './preset-step';
import { AddLessonRequest, AuthoringState, DraftDetail, DraftFile, DraftFileText, EngineInfo, HistoryStep, HostRecording, LessonSummary, PresetInfo, PublishedDraft, Regraded, SimReadings, StartDraftRequest, StartedDraft } from './contracts';

/**
 * A refusal arrives as an Error whose message is written for the author.
 * Provided with the constructor's routes, never in the root: AUTHORING_HOST is only known there.
 */
@Injectable()
export class AuthoringApi {
  private readonly host = inject(AUTHORING_HOST);
  private readonly base = this.host.api;
  private described?: Promise<EngineInfo>;

  /** Asked once. */
  engine(): Promise<EngineInfo> {
    return (this.described ??= this.send<EngineInfo>('GET', '', undefined, this.host.engine));
  }

  state(): Promise<AuthoringState> {
    return this.send('GET', '');
  }

  start(request: StartDraftRequest): Promise<StartedDraft> {
    return this.send('POST', '/drafts', request);
  }

  draft(id: string): Promise<DraftDetail> {
    return this.send('GET', this.of(id));
  }

  remove(id: string): Promise<void> {
    return this.send('DELETE', this.of(id));
  }

  /** Puts the course into the school as it stands, so it can be flown. */
  tryInSchool(id: string): Promise<void> {
    return this.send('POST', `${this.of(id)}/try`);
  }

  /** Only this changes a course's version. */
  publish(id: string): Promise<PublishedDraft> {
    return this.send('POST', `${this.of(id)}/publish`);
  }

  files(id: string): Promise<DraftFile[]> {
    return this.send('GET', `${this.of(id)}/files`);
  }

  file(id: string, path: string): Promise<DraftFileText> {
    return this.send('GET', this.fileOf(id, path));
  }

  /** The answer is what a school says of the course now. */
  saveFile(id: string, path: string, text: string): Promise<DraftDetail> {
    return this.send('PUT', this.fileOf(id, path), { text });
  }

  removeFile(id: string, path: string): Promise<DraftDetail> {
    return this.send('DELETE', this.fileOf(id, path));
  }

  lessons(id: string): Promise<LessonSummary[]> {
    return this.send('GET', `${this.of(id)}/lessons`);
  }

  /** With its exercise when it is flown, at the end of a section. */
  addLesson(id: string, request: AddLessonRequest): Promise<DraftDetail> {
    return this.send('POST', `${this.of(id)}/lessons`, request);
  }

  /** Its exercise goes with it. */
  removeLesson(id: string, lesson: string): Promise<DraftDetail> {
    return this.send('DELETE', `${this.of(id)}/lessons/${encodeURIComponent(lesson)}`);
  }

  presets(): Promise<PresetInfo[]> {
    return this.send('GET', '/presets');
  }

  /** Makes a step and its checks from the filled-in inputs. Nothing is written. */
  applyPreset(id: string, inputs: Record<string, string>): Promise<AppliedPreset> {
    return this.send('POST', `/presets/${encodeURIComponent(id)}`, { inputs });
  }

  /** Flown in this course or in the one it was copied from. */
  recordings(id: string, exercise: string): Promise<HostRecording[]> {
    return this.send('GET', `${this.of(id)}/recordings?exercise=${encodeURIComponent(exercise)}`);
  }

  /** Uses the exercise as the course has it saved. Nothing is stored. */
  regrade(id: string, exercise: string, recording: string): Promise<Regraded> {
    return this.send('POST', `${this.of(id)}/regrade?exercise=${encodeURIComponent(exercise)}&recording=${encodeURIComponent(recording)}`);
  }

  /** Without values, no sim is connected. */
  readings(): Promise<SimReadings> {
    return this.send('GET', '/readings');
  }

  undo(id: string): Promise<HistoryStep> {
    return this.send('POST', `${this.of(id)}/undo`);
  }

  redo(id: string): Promise<HistoryStep> {
    return this.send('POST', `${this.of(id)}/redo`);
  }

  /** The course as one file. */
  archiveUrl(id: string): string {
    return `${this.base}${this.of(id)}/archive`;
  }

  private of(id: string): string {
    return `/drafts/${encodeURIComponent(id)}`;
  }

  private fileOf(id: string, path: string): string {
    return `${this.of(id)}/file?path=${encodeURIComponent(path)}`;
  }

  private async send<T>(method: string, path: string, body?: unknown, address = this.base + path): Promise<T> {
    const response = await fetch(address, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    if (!response.ok) {
      const refused = await response.json().catch(() => null);
      throw new Error(refused?.error ?? `Request failed (${response.status}).`);
    }
    return (response.status === 204 ? undefined : await response.json()) as T;
  }
}
