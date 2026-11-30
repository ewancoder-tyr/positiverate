import { describe, expect, it } from 'vitest';
import { ReportableRecording } from '../api/contracts';
import { recordingOnPage, recordingToReport } from './report-problem';

const recording = (id: string, running = false): ReportableRecording =>
  ({ id, courseId: 'c', exerciseId: 'e', startedAt: '2026-01-01T00:00:00Z', running });

describe('the recording a report takes', () => {
  it('is the one in progress before any other', () => {
    expect(recordingToReport([recording('now', true), recording('old')], '/attempts/old')).toBe('now');
  });

  it('is the one on the page when nothing is being recorded', () => {
    expect(recordingToReport([recording('a'), recording('b')], '/attempts/b?try=2')).toBe('b');
    expect(recordingOnPage('/exercises/attempts')).toBeNull();
  });

  it('is none on any other page', () => {
    expect(recordingToReport([recording('a')], '/plan')).toBe('');
  });
});
