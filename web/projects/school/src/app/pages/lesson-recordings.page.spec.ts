import { describe, expect, it } from 'vitest';
import { AttemptSummary } from '../api.service';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { LessonRecordingsPage } from './lesson-recordings.page';

const syllabus = realSyllabus();
const lesson = syllabus.lessons.find((l) => l.id === 'straight-level')!;

describe('LessonRecordingsPage', () => {
  it('lists earlier recordings, newest first as the server gives them, each a link to its debrief', async () => {
    const past: AttemptSummary[] = [
      { id: 'a2', startedAt: '2026-11-02T10:00:00Z', score: 98.4, tries: 2, assessedPassed: true, passed: true, waivedCount: 0, syllabusVersion: 1, graderVersion: '7', partsPassed: [], partScores: {}, partsFlown: [], flightId: 'f1' },
      { id: 'a1', startedAt: '2026-11-01T10:00:00Z', score: 60, tries: 1, assessedPassed: false, passed: true, waivedCount: 1, syllabusVersion: 1, graderVersion: '7', partsPassed: [], partScores: {}, partsFlown: [], flightId: 'f1' },
    ];
    const page = await showPage(LessonRecordingsPage, { syllabus, inputs: { id: lesson.id }, api: { attempts: () => Promise.resolve(past) } });
    const rows = [...page.element.querySelectorAll('.past a')];
    expect(rows.map((a) => a.getAttribute('href'))).toEqual(['/attempts/a2', '/attempts/a1']);
    expect(rows[0].textContent).toContain('98 · 2 tries');
    expect(rows.map((r) => r.querySelector('.open')?.textContent?.trim())).toEqual(['Debrief →', 'Debrief →']);
    expect(page.texts('.lesson-tabs a')).toEqual(['Fly the lesson', 'What is graded', 'Recordings']);
    expect(rows[1].textContent).toContain('✓ Passed · 1 accepted');
  });

  it('says so when nothing has been recorded yet', async () => {
    const page = await showPage(LessonRecordingsPage, { syllabus, inputs: { id: lesson.id }, api: { attempts: () => Promise.resolve([]) } });
    expect(page.text()).toContain('No recordings yet.');
  });
});
