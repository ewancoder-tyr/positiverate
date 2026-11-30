import { describe, expect, it, vi } from 'vitest';
import { LogEntry, Logbook } from '../api.service';
import { realSyllabus, showPage } from '../testing/page.spec-helper';
import { LogbookPage } from './logbook.page';

const syllabus = realSyllabus();
const lesson = syllabus.lessons[0];

const entry = (over: Partial<LogEntry>): LogEntry => ({
  id: 'f1', courseId: 'ppl', exerciseId: lesson.id, lesson: lesson.title, passed: true, flightId: 'flight', flightSeconds: 2400, aircraft: 'Cessna 172', startWallMs: Date.UTC(2026, 10, 1, 10), departure: 'KPAO', arrival: 'KSQL', seconds: 1800, airborneSeconds: 1500,
  landings: 1, pausedSeconds: 0, acceleratedSeconds: 0, endedInAir: false, hidden: false, ...over,
});
const book = (entries: LogEntry[]): Logbook => ({
  entries,
  // The pilot's hours: each different requirement once, counted from every course.
  requirements: [
    { id: 'total', label: 'Total flight time', unit: 'hours', required: 40, done: 2, source: '14 CFR 61.109(a)' },
    { id: 'solo', label: 'Solo flight', unit: 'hours', required: 10, done: 0, note: 'The lessons flown alone.' },
  ],
  // What each course asks, counted from the flying in it. The course 'ifr' asks for nothing.
  perCourse: [
    { courseId: 'ppl', title: 'Private pilot', items: [{ id: 'total', label: 'Total flight time', unit: 'hours', required: 40, done: 1.8, source: '14 CFR 61.109(a)' }] },
    { courseId: 'more', title: 'Further', items: [{ id: 'total', label: 'Total flight time', unit: 'hours', required: 40, done: 0, source: '14 CFR 61.109(a)' }] },
  ],
  totals: { seconds: 7200, airborneSeconds: 6000, landings: 3, flights: entries.length, airports: 2, perAircraft: [{ aircraft: 'Cessna 172', seconds: 7200 }], perCourse: [{ courseId: 'ppl', title: 'Private pilot', seconds: 7200 }] },
});

describe('LogbookPage', () => {
  it('shows the totals and the progress toward what the course asks for', async () => {
    const page = await showPage(LogbookPage, { syllabus, api: { logbook: () => Promise.resolve(book([entry({})])) } });
    expect(page.texts('.log-stats b')).toEqual(['2:00', '1', '3', '2']);
    expect(page.texts('.log-progress h2')).toEqual(['Toward the requirements']);
    expect(page.text()).toContain('Counted from all your flying.');
    expect(page.text()).toContain('2 of 40 hours');
    expect(page.text()).toContain('0 of 10 hours');
    expect([...page.element.querySelectorAll('.bar')].map((b) => b.getAttribute('aria-valuenow'))).toEqual(['5', '0']);
    expect(page.text()).toContain('does not count toward a pilot certificate');
    expect(page.texts('.per-aircraft li span')).toEqual(['Cessna 172', '2:00', 'Private pilot', '2:00']);
  });

  it('lists each recording with its route, time, and lesson', async () => {
    const flights = [
      entry({ id: 'a1' }),
      entry({ id: 'f2', lesson: undefined, passed: false, arrival: undefined, endedInAir: true, pausedSeconds: 120, acceleratedSeconds: 60 }),
    ];
    const page = await showPage(LogbookPage, { syllabus, api: { logbook: () => Promise.resolve(book(flights)) } });
    const rows = [...page.element.querySelectorAll('tbody tr')];
    expect(rows).toHaveLength(2);
    expect(rows[0].textContent).toContain('KPAO');
    expect(rows[0].textContent).toContain('KSQL');
    expect(rows[0].querySelector('.log-ex')?.textContent).toContain(`✓ ${lesson.title}`);
    expect(rows[0].querySelector('.log-ex')?.getAttribute('href')).toBe('/attempts/a1');
    expect(rows[1].querySelector('.log-ex')?.textContent).toContain(`✗ ${lesson.id}`);
    expect(rows[1].textContent).toContain('In the air');
    expect(rows[1].textContent).toContain('3 min left out');
  });

  it('leaves a flight out of the totals on request, and reads the logbook again', async () => {
    const logbook = vi.fn(() => Promise.resolve(book([entry({})])));
    const setLogHidden = vi.fn(() => Promise.resolve());
    const page = await showPage(LogbookPage, { syllabus, api: { logbook, setLogHidden } });
    await page.click('Don’t count');
    expect(setLogHidden).toHaveBeenCalledWith('f1', true);
    expect(logbook).toHaveBeenCalledTimes(2);
  });

  it('shows one course at a time when there are several: its lines and its own totals', async () => {
    const two = book([entry({ id: 'a1' }), entry({ id: 'a2', courseId: 'ifr', lesson: 'Holding', seconds: 600, landings: 0, flightId: 'other', departure: 'KOAK', arrival: 'KOAK' })]);
    two.totals.perCourse = [{ courseId: 'ppl', title: 'Private pilot', seconds: 6600 }, { courseId: 'ifr', seconds: 600 }];
    const page = await showPage(LogbookPage, { syllabus, api: { logbook: () => Promise.resolve(two) } });
    expect(page.texts('.log-courses button')).toEqual(['All courses', 'Private pilot', 'ifr']);
    expect(page.element.querySelectorAll('tbody tr')).toHaveLength(2);
    expect(page.texts('thead th')).toContain('Course');
    expect(page.text()).toContain('By course');

    await page.click('ifr');
    expect([...page.element.querySelectorAll('tbody tr')].map((r) => r.querySelector('.log-ex')?.textContent?.trim())).toEqual(['✓ Holding']);
    expect(page.texts('.log-stats b')).toEqual(['0:10', '1', '0', '1']);
    expect(page.texts('thead th')).not.toContain('Course');
    expect(page.text()).not.toContain('By course');

    await page.click('All courses');
    expect(page.texts('.log-stats b')[0]).toBe('2:00');
  });

  it('shows the required hours once: the pilot’s with no course chosen, a course’s own with one chosen, none for a course that asks for nothing', async () => {
    const two = book([entry({ id: 'a1' }), entry({ id: 'a2', courseId: 'ifr', lesson: 'Holding', seconds: 600, flightId: 'other' })]);
    two.totals.perCourse = [{ courseId: 'ppl', title: 'Private pilot', seconds: 6600 }, { courseId: 'ifr', seconds: 600 }];
    const page = await showPage(LogbookPage, { syllabus, api: { logbook: () => Promise.resolve(two) } });
    // Two courses ask for the same hours, and there is one panel, not one for each.
    expect(page.texts('.log-progress h2')).toEqual(['Toward the requirements']);
    expect(page.texts('.log-progress-head .mono')).toEqual(['2 of 40 hours', '0 of 10 hours']);

    await page.click('Private pilot');
    expect(page.texts('.log-progress h2')).toEqual(['Toward the requirements of Private pilot']);
    expect(page.text()).toContain('Counted from your flying in this course.');
    expect(page.texts('.log-progress-head .mono')).toEqual(['1.8 of 40 hours']);

    await page.click('ifr');
    expect(page.texts('.log-progress h2')).toEqual([]);
  });

  it('offers no choice of course when there is only one', async () => {
    const page = await showPage(LogbookPage, { syllabus, api: { logbook: () => Promise.resolve(book([entry({})])) } });
    expect(page.element.querySelector('.log-courses')).toBeNull();
    expect(page.texts('thead th')).not.toContain('Course');
    expect(page.text()).toContain('By course');
  });

  it('dims a flight that does not count, and offers to count it', async () => {
    const page = await showPage(LogbookPage, { syllabus, api: { logbook: () => Promise.resolve(book([entry({ hidden: true })])) } });
    expect(page.element.querySelector('tbody tr')?.classList.contains('is-hidden')).toBe(true);
    expect(page.texts('.waive')).toEqual(['Count it']);
  });

  it('says so when there are no flights, and when the server is down', async () => {
    const empty = await showPage(LogbookPage, { syllabus, api: { logbook: () => Promise.resolve(book([])) } });
    expect(empty.text()).toContain('Nothing logged yet.');
    const down = await showPage(LogbookPage, { syllabus });
    expect(down.text()).toContain('The server isn’t running, so the logbook can’t be read right now.');
  });
});
