import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ApiService } from '../api.service';
import { CourseSummary, StudentPreferences } from '../api/contracts';
import { ControlService } from '../control.service';
import { ProgressService } from '../progress.service';
import { CertificatePage } from './certificate.page';

const course = (done: number, more: Partial<CourseSummary> = {}): CourseSummary => ({
  manifest: { id: 'ppl', format: 1, version: 1, title: 'Private pilot', summary: '', author: 'A test', aircraft: 'C172' },
  stages: 7, lessons: 30, done, place: 'main', ...more,
});

async function page(summary: CourseSummary, preferences: StudentPreferences = {}) {
  const savePreferences = vi.fn((p: StudentPreferences) => Promise.resolve({ done: {}, preferences: p }));
  const api = {
    courseId: 'ppl',
    courses: () => Promise.resolve({ active: 'ppl', courses: [summary], refused: [], folders: [], hidden: [] }),
    student: () => Promise.resolve({ done: {}, preferences }),
    savePreferences,
  };
  TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: ApiService, useValue: api }, { provide: ControlService, useValue: { readOnly: () => false } }] });
  await TestBed.inject(ProgressService).load();
  const fixture = TestBed.createComponent(CertificatePage);
  fixture.componentRef.setInput('id', 'ppl');
  await fixture.whenStable();
  fixture.detectChanges();
  const element = fixture.nativeElement as HTMLElement;
  return { fixture, element, savePreferences, text: () => (element.textContent ?? '').replace(/\s+/g, ' ') };
}

describe('CertificatePage', () => {
  it('certifies a completed course: the student’s name, the course, the day, and the mastery of its weakest lesson', async () => {
    const { element, text } = await page(course(30, { completedAt: '2026-11-27T10:00:00Z', mastery: { level: 3, captain: false } }), { pilotName: 'A. Pilot' });

    expect(text()).toContain('Certificate of completion');
    expect(element.querySelector<HTMLInputElement>('input.name')!.value).toBe('A. Pilot');
    expect(text()).toContain('Private pilot');
    expect(text()).toContain('27 November 2026');
    expect(text()).toContain('Confident');
    expect(text()).toContain('Mastery level 3 of 5 in every flown lesson');
    expect(element.querySelectorAll('app-course-seal .star').length).toBe(5);
    expect(element.querySelectorAll('app-course-seal .star.on').length).toBe(3);
    expect(text()).toContain('Not an FAA pilot certificate');
  });

  it('names Captain when every flown lesson was flawless, and keeps the levels out when the student hides them', async () => {
    const captain = course(30, { completedAt: '2026-11-27T10:00:00Z', mastery: { level: 5, captain: true } });
    expect((await page(captain)).text()).toContain('Captain');
    TestBed.resetTestingModule();

    const hidden = await page(captain, { hideMastery: true });
    expect(hidden.text()).not.toContain('Captain');
    expect(hidden.element.querySelectorAll('app-course-seal .star').length).toBe(0);
  });

  it('keeps the name typed on it with the student’s preferences', async () => {
    const { element, savePreferences } = await page(course(30, { completedAt: '2026-11-27T10:00:00Z' }));
    const name = element.querySelector<HTMLInputElement>('input.name')!;
    name.value = '  Sam Pilot ';
    name.dispatchEvent(new Event('change'));

    expect(savePreferences).toHaveBeenCalledWith(expect.objectContaining({ pilotName: 'Sam Pilot' }));
  });

  it('says what is left of a course not yet complete', async () => {
    const { text, element } = await page(course(27));

    expect(text()).toContain('Unable: Private pilot is not complete yet. 3 lessons are still to do.');
    expect(element.querySelector('app-course-certificate')).toBeNull();
  });
});
