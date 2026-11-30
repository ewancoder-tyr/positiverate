import { Location } from '@angular/common';
import { TestBed } from '@angular/core/testing';
import { ApiService } from '../api.service';
import { CatalogCourse, CatalogResponse } from '../api/contracts';
import { ControlService } from '../control.service';
import { CourseCatalog } from './course-catalog';

const offer = (id: string, state: string, more: Partial<CatalogCourse> = {}): CatalogCourse => ({
  id, version: 2, title: `Course ${id}`, summary: `About ${id}.`, author: 'A test', aircraft: 'C172', stages: 3, lessons: 12, official: false, size: 45_000_000, state, updatedAt: '2026-11-20T12:00:00Z', addedAt: '2026-11-01T12:00:00Z', ...more,
});

const COURSES = { courses: [], refused: [], folders: [] };

async function catalog(response: CatalogResponse | Error, more: object = {}, readOnly = false) {
  const api = {
    catalog: vi.fn(() => (response instanceof Error ? Promise.reject(response) : Promise.resolve(response))),
    refreshCatalog: vi.fn(() => Promise.resolve<CatalogResponse>({ state: 'ok', courses: [], host: 'catalog.example' })),
    courses: vi.fn(() => Promise.resolve(COURSES)),
    courseId: null,
    ...more,
  };
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: api }, { provide: ControlService, useValue: { readOnly: () => readOnly } }] });
  const fixture = TestBed.createComponent(CourseCatalog);
  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  return { fixture, element, api, settle, text: () => (element.textContent ?? '').replace(/\s+/g, ' ') };
}

describe('CourseCatalog', () => {
  it('shows nothing when the school has no catalog, or does not answer', async () => {
    const off = await catalog({ state: 'off', courses: [] });
    expect(off.text().trim()).toBe('');

    TestBed.resetTestingModule();
    const silent = await catalog(new Error('Request failed (500).'));
    expect(silent.text().trim()).toBe('');
  });

  it('says in one quiet line that the catalog cannot be read, and asks again when told to', async () => {
    const { element, text, api, settle } = await catalog({ state: 'unavailable', courses: [], host: 'catalog.example', problem: 'The catalog did not accept the connection.' });

    const note = element.querySelector('.unavailable')!;
    expect(note.getAttribute('role')).toBe('status');
    expect(text()).toContain('The catalog did not accept the connection.');
    expect(text()).toContain('Your courses work as usual');
    expect(element.querySelector('.problem')).toBeNull();
    expect(element.querySelector('.catalog')).toBeNull();

    note.querySelector('button')!.click();
    await settle();
    expect(api.refreshCatalog).toHaveBeenCalled();
    expect(text()).toContain('More courses to download');
  });

  it('in a school with no course, puts the first finished course of ours on top to start with, and opens the school on it', async () => {
    const installFromCatalog = vi.fn(() => Promise.resolve({ installed: true, course: { id: 'first', title: 'Course first', version: 2 } }));
    const { fixture, element, text, api, settle } = await catalog({
      state: 'ok', host: 'catalog.example', courses: [
        offer('theirs', 'available'),
        offer('unfinished', 'available', { official: true, unfinished: true }),
        offer('first', 'available', { official: true }),
        offer('second', 'available', { official: true }),
      ],
    }, { installFromCatalog });
    expect(element.querySelector('.start')).toBeNull();
    expect(element.querySelectorAll('.offer')).toHaveLength(4);

    fixture.componentRef.setInput('starting', true);
    await settle();

    const start = element.querySelector('.start')!;
    expect(start.textContent).toContain('Start here');
    expect(start.querySelector('h2')!.textContent).toBe('Course first');
    expect(start.querySelector('.size')!.textContent).toBe('45 MB');
    expect([...element.querySelectorAll('.offer h3')].map((h) => h.textContent!.trim().replace(/\s+/g, ' '))).toEqual(['Course unfinishedWIP', 'Course second', 'Course theirs']);

    const replaced = vi.spyOn(TestBed.inject(Location), 'replaceState');
    start.querySelector<HTMLButtonElement>('button.primary')!.click();
    await settle();

    expect(installFromCatalog).toHaveBeenCalledWith('first');
    expect(replaced).toHaveBeenCalledWith('/');
    expect(api.courses).toHaveBeenCalled();
    expect(text()).toContain('Course first, version 2');
  });

  it('lists only the courses the school does not have, ours marked and other people\'s apart, each with its size beside the download', async () => {
    const { element, text } = await catalog({
      state: 'ok', host: 'catalog.example', courses: [
        offer('ours', 'installed', { official: true, title: 'C172 PPL: First Solo', installedVersion: 2 }),
        offer('extreme', 'available', { official: true, title: 'Extreme', aircraftName: 'Cessna 172', laterVersion: 3 }),
        offer('sky', 'available', { size: 300_000, stages: 1, lessons: 1, unfinished: true }),
        offer('ifr', 'update', { installedVersion: 1 }),
        offer('both', 'twice', { installedVersion: 1 }),
        offer('jet', 'newerSchool', { laterVersion: 2 }),
      ],
    });

    expect(text()).toContain('More courses to download');
    expect(text()).toContain('From catalog.example');
    const cards = [...element.querySelectorAll('.offer')];
    // A course the school has is on its own card above, never here as well.
    expect(cards.map((card) => card.querySelector('h3')!.firstChild!.textContent)).toEqual(['Extreme', 'Course sky', 'Course jet']);
    expect(cards.map((card) => !!card.querySelector('h3 app-wip-mark'))).toEqual([false, true, false]);
    expect(cards.map((card) => card.classList.contains('unfinished'))).toEqual([false, true, false]);

    expect(cards[0].textContent).toContain('Official');
    expect(cards[0].textContent).toContain('Cessna 172');
    expect(cards[0].querySelector('button')!.textContent).toBe('Download');
    expect(cards[0].querySelector('.get .size')!.textContent).toBe('45 MB');
    expect(cards[0].textContent).toContain('Version 3 needs a newer school');
    const heading = element.querySelector('.community')!;
    expect(heading.textContent).toBe('Community courses');
    expect(cards[0].compareDocumentPosition(heading) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(heading.compareDocumentPosition(cards[1]) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    expect(cards[1].textContent).not.toContain('Official');
    expect(cards[1].textContent).toContain('1 stage, 1 lesson');
    expect(cards[1].querySelector('.size')!.textContent).toBe('under 1 MB');
    expect(cards[2].querySelector('button')).toBeNull();
    expect(cards[2].textContent).toContain('Needs a newer school');
  });

  it('says so when the school has every course of the catalog', async () => {
    const { text } = await catalog({ state: 'ok', host: 'catalog.example', courses: [offer('ours', 'installed', { official: true })] });

    expect(text()).toContain('You have every course of the catalog.');
  });

  it('searches the names and sorts by name or by date', async () => {
    const { fixture, element, settle, text } = await catalog({
      state: 'ok', host: 'catalog.example', courses: [
        offer('b', 'available', { title: 'Bravo night', updatedAt: '2026-11-10T00:00:00Z', addedAt: '2026-10-01T00:00:00Z' }),
        offer('a', 'available', { title: 'Alpha crosswind', updatedAt: '2026-11-22T00:00:00Z', addedAt: '2026-09-01T00:00:00Z' }),
        offer('c', 'available', { title: 'Charlie Night flying', updatedAt: '2026-11-15T00:00:00Z', addedAt: '2026-11-15T00:00:00Z' }),
      ],
    });
    const titles = () => [...element.querySelectorAll('.offer h3')].map((h) => h.textContent!.trim());
    expect(titles()).toEqual(['Bravo night', 'Alpha crosswind', 'Charlie Night flying']);

    fixture.componentRef.setInput('sort', 'name');
    await settle();
    expect(titles()).toEqual(['Alpha crosswind', 'Bravo night', 'Charlie Night flying']);
    fixture.componentRef.setInput('sort', 'updated');
    await settle();
    expect(titles()).toEqual(['Alpha crosswind', 'Charlie Night flying', 'Bravo night']);
    fixture.componentRef.setInput('sort', 'added');
    await settle();
    expect(titles()).toEqual(['Charlie Night flying', 'Bravo night', 'Alpha crosswind']);

    fixture.componentRef.setInput('query', 'NIGHT');
    await settle();
    expect(titles()).toEqual(['Charlie Night flying', 'Bravo night']);
    fixture.componentRef.setInput('query', 'glider');
    await settle();
    expect(titles()).toEqual([]);
    expect(text()).toContain('No course to download is called “glider”.');
  });

  it('has the school download a course, is busy meanwhile, and follows the change without a refresh', async () => {
    let finish!: (result: object) => void;
    const installFromCatalog = vi.fn(() => new Promise<object>((resolve) => { finish = resolve; }));
    const { element, api, settle, text } = await catalog({ state: 'ok', host: 'catalog.example', courses: [offer('sky', 'available'), offer('ifr', 'available')] }, { installFromCatalog });
    const buttons = () => [...element.querySelectorAll<HTMLButtonElement>('.offer button')];

    buttons()[0].click();
    await settle();
    // Only the course is named: the school knows where it is and what it must hash to.
    expect(installFromCatalog).toHaveBeenCalledWith('sky');
    expect(buttons()[0].textContent).toBe('Downloading…');
    expect(buttons().every((button) => button.disabled)).toBe(true);

    api.catalog.mockImplementation(() => Promise.resolve({ state: 'ok', host: 'catalog.example', courses: [offer('sky', 'installed', { installedVersion: 2 }), offer('ifr', 'available')] }));
    api.courses.mockImplementation(() => Promise.resolve({ ...COURSES, courses: [{ manifest: { id: 'sky' } }] as never }));
    api.catalog.mockClear();
    finish({ installed: true, course: { id: 'sky', title: 'Course sky', version: 2 } });
    await settle();
    await settle();

    expect(api.courses).toHaveBeenCalled();
    expect(api.catalog).toHaveBeenCalled();
    expect([...element.querySelectorAll('.offer h3')].map((h) => h.textContent!.trim())).toEqual(['Course ifr']);
    expect(text()).toContain('Course sky, version 2, is installed.');
    expect(buttons()[0].disabled).toBe(false);
  });

  it('offers no download on a device that may not change anything', async () => {
    const { element } = await catalog({ state: 'ok', host: 'catalog.example', courses: [offer('sky', 'available')] }, {}, true);

    expect(element.querySelector<HTMLButtonElement>('.offer button')!.disabled).toBe(true);
  });
});
