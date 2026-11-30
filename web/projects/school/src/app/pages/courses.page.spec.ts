import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ApiService } from '../api.service';
import { CourseSummary, CoursesResponse } from '../api/contracts';
import { CoursesPage } from './courses.page';

const course = (id: string, title: string, done: number): CourseSummary => ({
  manifest: { id, format: 1, version: 1, title, summary: `About ${title}.`, author: 'A test', aircraft: 'C172' },
  stages: 2, lessons: 10, done, place: 'main',
});

const MAIN = { place: 'main', path: '/school/courses', takesNew: true, exists: true, writable: true };
const EXTRA = { place: 'extra', path: '/mnt/d/courses', takesNew: true, exists: true, writable: true };

async function page(courses: CoursesResponse, savePreferences = vi.fn(() => Promise.reject(new Error('End the exercise in progress before changing course.'))), more: object = {}) {
  const api = { courses: vi.fn(() => Promise.resolve(courses)), courseId: courses.active ?? null, student: () => Promise.resolve({ done: {}, preferences: {} }), savePreferences, courseArchiveUrl: (id: string) => `/api/courses/${id}/archive`, catalog: () => Promise.resolve({ state: 'off', courses: [] }), courseVoices: () => Promise.resolve([]), ...more };
  TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: ApiService, useValue: api }] });
  const fixture = TestBed.createComponent(CoursesPage);
  await fixture.whenStable();
  fixture.detectChanges();
  return { fixture, text: () => (fixture.nativeElement as HTMLElement).textContent ?? '', savePreferences, api };
}

describe('CoursesPage', () => {
  it('lists the installed courses, marks the one being taken, and offers the others', async () => {
    const { fixture, text } = await page({ active: 'ppl', courses: [course('ppl', 'Private pilot', 4), course('ifr', 'Instruments', 0)], refused: [], folders: [MAIN], hidden: [] });

    expect(text()).toContain('Private pilot');
    expect(text()).toContain('4/10 lessons');
    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('.course');
    expect(cards[0].textContent).toContain('Taking now');
    expect(cards[0].textContent).toContain('Continue');
    expect(cards[1].textContent).toContain('Take this course');
    expect(text()).not.toContain('Could not be read');
  });

  it('shows every course once: yours with what the catalog has of each, then the ones to download, both found by name', async () => {
    const offer = (id: string, title: string, state: string, updatedAt: string) => ({
      id, version: 1, title, summary: '', author: 'A test', aircraft: 'C172', stages: 1, lessons: 3, official: true, size: 9_000_000, state, updatedAt, addedAt: updatedAt,
    });
    const catalog = () => Promise.resolve({ state: 'ok', host: 'catalog.example', courses: [
      offer('ppl', 'Private pilot', 'installed', '2026-11-01T00:00:00Z'), offer('night', 'Night flying', 'available', '2026-11-22T00:00:00Z'),
    ] });
    const { fixture, text } = await page({ active: 'ppl', courses: [course('ppl', 'Private pilot', 4), course('mine', 'Made here', 0)], refused: [], folders: [MAIN], hidden: [] }, undefined, { catalog });
    await fixture.whenStable();
    fixture.detectChanges();
    const element = fixture.nativeElement as HTMLElement;
    const titles = (selector: string) => [...element.querySelectorAll(selector)].map((h) => h.textContent!.trim());

    expect(titles('.course h3')).toEqual(['Private pilot', 'Made here']);
    expect(titles('.offer h3')).toEqual(['Night flying']);
    expect(titles('.course app-course-catalog-state')).toEqual(['From the catalog · up to date', 'Not in the catalog']);
    // The rare things are folded away, under the lists.
    expect(element.querySelector<HTMLDetailsElement>('details.advanced')!.open).toBe(false);
    expect(element.querySelector('details.advanced .install')).not.toBeNull();

    const search = element.querySelector<HTMLInputElement>('.find input[type=search]')!;
    search.value = 'night';
    search.dispatchEvent(new Event('input'));
    await fixture.whenStable();
    fixture.detectChanges();
    expect(titles('.course h3')).toEqual([]);
    expect(text()).toContain('None of your courses is called “night”.');
    expect(titles('.offer h3')).toEqual(['Night flying']);
  });

  it('marks a completed course with its seal, the day, its mastery, and the way to its certificate', async () => {
    const done = { ...course('ppl', 'Private pilot', 10), completedAt: '2026-11-27T10:00:00Z', mastery: { level: 2, captain: false } };
    const { fixture } = await page({ active: 'ppl', courses: [done, course('ifr', 'Instruments', 3)], refused: [], folders: [MAIN], hidden: [] });
    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('.course');

    const mark = cards[0].querySelector<HTMLAnchorElement>('a.completed')!;
    expect(mark.textContent).toContain('Course complete');
    expect(mark.textContent).toContain('27 Nov 2026');
    expect(mark.textContent).toContain('Steady');
    expect(mark.getAttribute('href')).toBe('/courses/ppl/certificate');
    expect(mark.querySelectorAll('app-course-seal .star.on').length).toBe(2);
    expect(cards[0].querySelector('.course-progress')).toBeNull();
    expect(cards[1].querySelector('a.completed')).toBeNull();
    expect(cards[1].textContent).toContain('3/10 lessons');
  });

  it('marks a course that says it is unfinished and greys it, and leaves it as usable as any other', async () => {
    const rough = course('rough', 'Rough', 0);
    rough.manifest.unfinished = true;
    const { fixture } = await page({ active: 'ppl', courses: [course('ppl', 'Private pilot', 4), rough], refused: [], folders: [MAIN], hidden: [] });

    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('.course');
    expect([...cards].map((card) => card.classList.contains('unfinished'))).toEqual([false, true]);
    expect([...cards].map((card) => card.querySelector('h3 app-wip-mark')?.textContent)).toEqual([undefined, 'WIP']);
    expect(cards[1].querySelector('app-wip-mark')?.getAttribute('aria-label')).toBe('Unfinished course');
    expect(cards[1].querySelector<HTMLButtonElement>('button.ghost')?.disabled).toBe(false);
    expect(cards[1].textContent).toContain('Take this course');
    expect(cards[1].textContent).toContain('Export');
  });

  it('says why another course cannot be taken right now', async () => {
    const { fixture, text, savePreferences } = await page({ active: 'ppl', courses: [course('ppl', 'Private pilot', 4), course('ifr', 'Instruments', 0)], refused: [], folders: [MAIN], hidden: [] });

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.course:not(.active) button')!.click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(savePreferences).toHaveBeenCalledWith({ activeCourse: 'ifr' });
    expect(text()).toContain('End the exercise in progress');
  });

  it('leads to the voice of every course', async () => {
    const { fixture } = await page({ active: 'ppl', courses: [course('ppl', 'Private pilot', 4), course('ifr', 'Instruments', 0)], refused: [], folders: [MAIN], hidden: [] });

    const links = [...(fixture.nativeElement as HTMLElement).querySelectorAll<HTMLAnchorElement>('.course a')].filter((a) => a.textContent?.trim() === 'Add voice');
    expect(links.map((a) => a.getAttribute('href'))).toEqual(['/courses/ppl/voice', '/courses/ifr/voice']);
  });

  it('names the course folders the school refused, and says so when none is installed', async () => {
    const { text } = await page({ courses: [], refused: [{ folder: 'broken', problem: 'entries.json is missing.', place: 'main' }], folders: [MAIN], hidden: [] });

    expect(text()).toContain('The school has no course yet');
    expect(text()).toContain('broken');
    expect(text()).toContain('entries.json is missing.');
  });

  it('offers to export and remove every course, and removes one once confirmed', async () => {
    const removeCourse = vi.fn(() => Promise.resolve());
    const { fixture, api, text } = await page({ active: 'ppl', courses: [course('ppl', 'Private pilot', 4), course('ifr', 'Instruments', 0)], refused: [], folders: [MAIN], hidden: [] }, undefined, { removeCourse });
    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('.course');
    // The course being taken is a course like the others.
    expect(cards[0].querySelector('.remove')).not.toBeNull();
    expect(cards[0].querySelector<HTMLAnchorElement>('a[download]')!.getAttribute('href')).toBe('/api/courses/ppl/archive');
    // With one courses folder, no course says where it lies.
    expect(cards[1].textContent).not.toContain('main folder');
    expect(text()).toContain('Courses:ExtraDir');
    const remove = cards[1].querySelector<HTMLButtonElement>('.remove')!;

    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    remove.click();
    await fixture.whenStable();
    expect(removeCourse).not.toHaveBeenCalled();

    confirm.mockReturnValue(true);
    api.courses.mockClear();
    remove.click();
    await fixture.whenStable();
    expect(confirm.mock.calls[0][0]).toContain('recordings');
    // The question names the folder that goes, and says it is kept aside.
    expect(confirm.mock.calls[0][0]).toContain('/school/courses/ifr');
    expect(confirm.mock.calls[0][0]).toContain('.removed');
    expect(removeCourse).toHaveBeenCalledWith('ifr', 'main');
    // The list is read again, so the page follows without a refresh.
    expect(api.courses).toHaveBeenCalled();
    confirm.mockRestore();
  });

  it('with a read-only main folder, hides a course instead of moving it, and shows a removed one again', async () => {
    const removeCourse = vi.fn(() => Promise.resolve());
    const showCourse = vi.fn(() => Promise.resolve());
    const updated = { ...course('ppl', 'Private pilot', 4), place: 'extra', covered: { place: 'main', version: 1, title: 'Private pilot' } };
    const { fixture, text } = await page(
      { active: 'ppl', courses: [updated, course('ifr', 'Instruments', 0)], refused: [], folders: [{ ...MAIN, takesNew: false, writable: false }, EXTRA], hidden: [{ id: 'vfr', place: 'main', title: 'Night flying', version: 3 }] },
      undefined, { removeCourse, showCourse });
    // A course standing in for one of the read-only folder is not installed twice.
    expect(fixture.nativeElement.querySelector('.duplicate')).toBeNull();
    expect(text()).toContain('Read-only.');
    expect(text()).not.toContain('Courses:ExtraDir');
    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('.course');
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);

    cards[1].querySelector<HTMLButtonElement>('.remove')!.click();
    await fixture.whenStable();
    expect(confirm.mock.calls[0][0]).toContain('only hidden');
    expect(confirm.mock.calls[0][0]).not.toContain('.removed');
    expect(removeCourse).toHaveBeenCalledWith('ifr', 'main');

    cards[0].querySelector<HTMLButtonElement>('.remove')!.click();
    await fixture.whenStable();
    expect(confirm.mock.calls[1][0]).toContain('.removed');
    expect(confirm.mock.calls[1][0]).toContain('hidden too');
    confirm.mockRestore();

    expect(text()).toContain('Night flying');
    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('.hidden-courses button')!.click();
    await fixture.whenStable();
    expect(showCourse).toHaveBeenCalledWith('vfr');
  });

  it('warns in red when a course is in both folders, names both copies, and removes the one chosen', async () => {
    const removeCourse = vi.fn(() => Promise.resolve());
    const twice = { ...course('ppl', 'Private pilot', 4), manifest: { ...course('ppl', 'Private pilot', 4).manifest, version: 2 }, place: 'extra', duplicate: { place: 'main', version: 1, title: 'Private pilot' } };
    const { fixture } = await page({ active: 'ppl', courses: [twice, { ...course('ifr', 'Instruments', 0), place: 'extra' }], refused: [], folders: [{ ...MAIN, takesNew: false }, EXTRA], hidden: [] }, undefined, { removeCourse });
    const cards = (fixture.nativeElement as HTMLElement).querySelectorAll('.course');

    const warning = cards[0].querySelector('.duplicate')!;
    expect(warning.getAttribute('role')).toBe('alert');
    expect(warning.textContent).toContain('installed twice');
    const copies = warning.querySelectorAll('li');
    expect(copies[0].textContent).toContain('Taught: version 2 in the additional folder');
    expect(copies[0].textContent).toContain('/mnt/d/courses/ppl');
    expect(copies[1].textContent).toContain('Not used: version 1 in the main folder');
    expect(copies[1].textContent).toContain('/school/courses/ppl');
    // Which copy goes is said on the copy: the card's own Remove is not there.
    expect(cards[0].querySelector('.course-actions .remove')).toBeNull();
    // With two folders every course says which one it is in, and a course in one folder has no warning.
    expect(cards[1].textContent).toContain('in the additional folder');
    expect(cards[1].querySelector('.duplicate')).toBeNull();

    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
    copies[1].querySelector<HTMLButtonElement>('button')!.click();
    await fixture.whenStable();
    expect(removeCourse).toHaveBeenCalledWith('ppl', 'main');
    confirm.mockRestore();
  });

  it('installs a course from a file the student chose, and says why a file is refused', async () => {
    const installCourse = vi.fn<(archive: Blob, replace?: boolean) => Promise<object>>(() => Promise.reject(new Error("The file isn't a zip archive, or it is damaged.")));
    const { fixture, text, api } = await page({ active: 'ppl', courses: [course('ppl', 'Private pilot', 4)], refused: [{ folder: 'broken', problem: 'Wrong.', place: 'main' }], folders: [MAIN], hidden: [] }, undefined, { installCourse });
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[type=file]')!;
    const choose = async () => {
      Object.defineProperty(input, 'files', { value: [new File(['zip'], 'course.zip')], configurable: true });
      input.dispatchEvent(new Event('change'));
      await fixture.whenStable();
      fixture.detectChanges();
    };
    expect(text()).toContain('Install a course from a file');
    expect((fixture.nativeElement as HTMLElement).querySelector('.refused .remove')).not.toBeNull();

    await choose();
    expect(installCourse).toHaveBeenCalled();
    expect(text()).toContain("isn't a zip archive");

    installCourse.mockResolvedValue({ installed: true, course: { id: 'ifr', title: 'Instruments', version: 2 } });
    api.courses.mockClear();
    await choose();
    expect(text()).not.toContain("isn't a zip archive");
    expect(text()).toContain('Instruments, version 2, is installed.');
    expect(api.courses).toHaveBeenCalled();
  });

  it('asks before replacing a course that is installed, and warns when the file is older', async () => {
    const installCourse = vi.fn<(archive: Blob, replace?: boolean) => Promise<object>>((_, replace) =>
      Promise.resolve({ installed: !!replace, course: { id: 'ppl', title: 'Private pilot', version: 1 }, existing: replace ? undefined : { place: 'main', version: 2, title: 'Private pilot' } }));
    const { fixture, text } = await page({ active: 'ifr', courses: [course('ppl', 'Private pilot', 4), course('ifr', 'Instruments', 0)], refused: [], folders: [MAIN], hidden: [] }, undefined, { installCourse });
    const input = (fixture.nativeElement as HTMLElement).querySelector<HTMLInputElement>('input[type=file]')!;
    const choose = async () => {
      Object.defineProperty(input, 'files', { value: [new File(['zip'], 'course.zip')], configurable: true });
      input.dispatchEvent(new Event('change'));
      await fixture.whenStable();
      fixture.detectChanges();
    };

    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    await choose();
    expect(confirm.mock.calls[0][0]).toContain('Private pilot version 2 is installed. Replace it with version 1?');
    expect(confirm.mock.calls[0][0]).toContain('an older version');
    // Declined: the file was only looked at.
    expect(installCourse).toHaveBeenCalledTimes(1);
    expect(installCourse.mock.calls[0][1]).toBeFalsy();
    expect(text()).not.toContain('is installed.');

    confirm.mockReturnValue(true);
    await choose();
    expect(installCourse).toHaveBeenLastCalledWith(expect.anything(), true);
    expect(text()).toContain('Private pilot, version 1, is installed.');
    confirm.mockRestore();
  });
});
