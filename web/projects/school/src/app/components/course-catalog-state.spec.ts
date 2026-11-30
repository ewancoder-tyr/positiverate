import { TestBed } from '@angular/core/testing';
import { ApiService } from '../api.service';
import { CatalogCourse, CatalogResponse } from '../api/contracts';
import { ControlService } from '../control.service';
import { CourseCatalogState } from './course-catalog-state';

const offer = (id: string, state: string, more: Partial<CatalogCourse> = {}): CatalogCourse => ({
  id, version: 2, title: `Course ${id}`, summary: '', author: 'A test', aircraft: 'C172', stages: 3, lessons: 12, official: true, size: 12_000_000, state,
  updatedAt: '2026-11-20T12:00:00Z', addedAt: '2026-11-01T12:00:00Z', ...more,
});

async function state(course: string, response: CatalogResponse, more: object = {}) {
  const api = { catalog: vi.fn(() => Promise.resolve(response)), courses: vi.fn(() => Promise.resolve({ courses: [], refused: [], folders: [], hidden: [] })), courseId: null, ...more };
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: api }, { provide: ControlService, useValue: { readOnly: () => false } }] });
  const fixture = TestBed.createComponent(CourseCatalogState);
  fixture.componentRef.setInput('course', course);
  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  return { element, settle, text: () => (element.textContent ?? '').replace(/\s+/g, ' ').trim() };
}

describe('CourseCatalogState', () => {
  it('says a course is the catalog\'s and up to date, or that the catalog has not got it', async () => {
    const catalog = { state: 'ok', host: 'catalog.example', courses: [offer('ppl', 'installed', { installedVersion: 2 })] };
    expect((await state('ppl', catalog)).text()).toBe('From the catalog · up to date');

    TestBed.resetTestingModule();
    expect((await state('mine', catalog)).text()).toBe('Not in the catalog');
  });

  it('says nothing when the school has no catalog or cannot read it', async () => {
    expect((await state('ppl', { state: 'off', courses: [] })).text()).toBe('');
    TestBed.resetTestingModule();
    expect((await state('ppl', { state: 'unavailable', courses: [], problem: 'Away.' })).text()).toBe('');
  });

  it('offers an update with its size, asks before it replaces the course, and says why it was refused', async () => {
    const installFromCatalog = vi.fn(() => Promise.reject(new Error('The file is not the one that was offered: its checksum is different. Nothing was installed.')));
    const { element, settle, text } = await state('ifr', { state: 'ok', courses: [offer('ifr', 'update', { installedVersion: 1 })] }, { installFromCatalog });

    expect(text()).toContain('Version 2 available');
    expect(element.querySelector('.size')!.textContent).toBe('12 MB');
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    element.querySelector('button')!.click();
    await settle();
    expect(confirm.mock.calls[0][0]).toContain('from version 1 to version 2');
    expect(confirm.mock.calls[0][0]).toContain('.removed');
    expect(installFromCatalog).not.toHaveBeenCalled();

    confirm.mockReturnValue(true);
    element.querySelector('button')!.click();
    await settle();
    expect(installFromCatalog).toHaveBeenCalledWith('ifr');
    expect(element.querySelector('.problem')!.textContent).toContain('checksum is different');
    confirm.mockRestore();
  });

  it('offers no update of a course installed twice', async () => {
    const { element, text } = await state('both', { state: 'ok', courses: [offer('both', 'twice', { installedVersion: 1 })] });

    expect(element.querySelector('button')).toBeNull();
    expect(text()).toContain('Remove one of the two copies, then update.');
  });
});
