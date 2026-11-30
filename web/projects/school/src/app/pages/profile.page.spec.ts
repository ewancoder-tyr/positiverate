import { describe, expect, it, vi } from 'vitest';
import { ProfileSettings } from '../api.service';
import { madeUpCourse } from '../testing/syllabus-files.spec-helper';
import { showPage } from '../testing/page.spec-helper';
import { ProfilePage } from './profile.page';

const syllabus = madeUpCourse([2]);
const SETTINGS: ProfileSettings = {
  active: 'ppl',
  profiles: [
    { id: 'relaxed', name: 'Relaxed', multipliers: { altitude: 1.5, speed: 1.5 } },
    { id: 'ppl', name: 'Realistic PPL', multipliers: { altitude: 1, speed: 1 } },
  ],
};

describe('ProfilePage', () => {
  it('shows the strictness profiles, with the active one and its numbers', async () => {
    const page = await showPage(ProfilePage, { syllabus, api: { profile: () => Promise.resolve(SETTINGS) } });
    expect(page.texts('.profile-tabs button')).toEqual(['Relaxed', 'Realistic PPL']);
    expect(page.texts('.profile-tabs button.on')).toEqual(['Realistic PPL']);
    expect(page.element.querySelector<HTMLInputElement>('.multipliers input')?.value).toBe('1');
  });

  it('measures the data for a backup, and leaves the replays out when asked', async () => {
    const sizes = { progressBytes: 872_000, progressPackedBytes: 300_000, replayBytes: 332_000_000, replayFlights: 57, recordings: 61, flights: 57 };
    const page = await showPage(ProfilePage, { syllabus, api: { profile: () => Promise.resolve(SETTINGS), backupSizes: () => Promise.resolve(sizes), backupUrl: (replays: boolean) => `/api/backup/file?replays=${replays}` } });
    expect(page.texts('.backup-sizes .mono')).toEqual(['872 KB', '300 KB', '332 MB', '332 MB']);
    const save = () => page.element.querySelector<HTMLAnchorElement>('app-data-backup a.primary')!;
    expect(save().getAttribute('href')).toBe('/api/backup/file?replays=true');
    expect(save().textContent).toContain('332 MB');

    page.element.querySelector<HTMLInputElement>('#backup-replays')!.click();
    await page.settle();
    expect(save().getAttribute('href')).toBe('/api/backup/file?replays=false');
    expect(save().textContent).toContain('300 KB');
    expect(page.texts('.backup-sizes .mono')[3]).toBe('left out');
  });

  it('leaves the choice of voice to each course, and says where it is made', async () => {
    const page = await showPage(ProfilePage, { syllabus, api: { profile: () => Promise.resolve(SETTINGS) } });
    expect(page.element.querySelector('app-voice-choice')).toBeNull();
    expect(page.element.querySelector('a[href="/courses"]')?.textContent).toBe('Courses');
  });


  it('holds the voice of this device and the choice to end a recording automatically, and tells a recording in progress', async () => {
    const setAutoEnd = vi.fn(() => Promise.resolve());
    const page = await showPage(ProfilePage, { syllabus, api: { profile: () => Promise.resolve(SETTINGS), setAutoEnd } });
    expect(page.element.querySelector('app-voice-controls input[type=range]')).not.toBeNull();
    page.live.state.set({ connected: true, prompts: [], attempt: { id: 'a1', courseId: 'positive-rate-ppl', exerciseId: 'x', elapsedS: 1, tryNumber: 1, done: false, autoEnd: false, partId: 'main', parts: [] } });
    await page.settle();
    page.element.querySelector<HTMLInputElement>('#auto-end')!.click();
    await page.settle();
    expect(page.student().preferences.autoEnd).toBe(true);
    expect(setAutoEnd).toHaveBeenCalledWith('a1', true);
  });

  it('saves the profile the student selects', async () => {
    const saveProfile = vi.fn((next: ProfileSettings) => Promise.resolve(next));
    const page = await showPage(ProfilePage, { syllabus, api: { profile: () => Promise.resolve(SETTINGS), saveProfile } });
    await page.click('Relaxed');
    expect(saveProfile).toHaveBeenCalledWith({ ...SETTINGS, active: 'relaxed' });
    expect(page.texts('.profile-tabs button.on')).toEqual(['Relaxed']);
    expect(page.element.querySelector<HTMLInputElement>('.multipliers input')?.value).toBe('1.5');
    expect(page.text()).toContain('Saved.');
  });

  it('saves a changed number into the active profile only', async () => {
    const saveProfile = vi.fn((next: ProfileSettings) => Promise.resolve(next));
    const page = await showPage(ProfilePage, { syllabus, api: { profile: () => Promise.resolve(SETTINGS), saveProfile } });
    const input = page.element.querySelector<HTMLInputElement>('.multipliers input')!;
    input.value = '2';
    input.dispatchEvent(new Event('change'));
    await page.settle();
    const saved = saveProfile.mock.calls[0][0];
    expect(saved.profiles[1].multipliers['altitude']).toBe(2);
    expect(saved.profiles[0].multipliers['altitude']).toBe(1.5);
  });

  it('says so when the server is down, and leaves out the X-Plane folder', async () => {
    const page = await showPage(ProfilePage, { syllabus });
    expect(page.text()).toContain('The server isn’t running, so strictness can’t be changed right now.');
    expect(page.text()).not.toContain('X-Plane folder');
  });

  it('shows where X-Plane was found, and saves another folder', async () => {
    const setXPlaneFolder = vi.fn(() => Promise.resolve({ path: '/sim', airports: 5, loading: false }));
    const page = await showPage(ProfilePage, { syllabus, api: { xplaneFolder: () => Promise.resolve({ path: '/games/X-Plane 12', airports: 1234, loading: false }), setXPlaneFolder } });
    expect(page.text()).toContain('airports in /games/X-Plane 12');
    const input = page.element.querySelector<HTMLInputElement>('.folder-row input')!;
    input.value = ' /sim ';
    input.dispatchEvent(new Event('input'));
    await page.settle();
    await page.click('Save');
    expect(setXPlaneFolder).toHaveBeenCalledWith('/sim');
  });

  it('says the school answers only on this computer, and lists its addresses once it is opened to the network', async () => {
    const closed = await showPage(ProfilePage, { syllabus, api: { devices: () => Promise.resolve({ open: false, urls: [] }) } });
    expect(closed.text()).toContain('The school answers only on this computer.');
    expect(closed.texts('.device-urls li')).toEqual([]);

    const open = await showPage(ProfilePage, { syllabus, api: { devices: () => Promise.resolve({ open: true, urls: ['http://192.168.1.20:4300'] }) } });
    expect(open.text()).not.toContain('The school answers only on this computer.');
    expect(open.texts('.device-urls li')).toEqual(['http://192.168.1.20:4300']);
  });

  it('asks for the folder when X-Plane was not found', async () => {
    const page = await showPage(ProfilePage, { syllabus, api: { xplaneFolder: () => Promise.resolve({ airports: 0, loading: false }) } });
    expect(page.texts('p.problem')).toEqual(['X-Plane was not found. Enter its folder below.']);
  });

  it('switches locking off and remembers it', async () => {
    const page = await showPage(ProfilePage, { syllabus });
    const box = page.element.querySelector<HTMLInputElement>('#lock-stages')!;
    expect(box.checked).toBe(true);
    box.click();
    await page.settle();
    expect(page.student().preferences.lockLessons).toBe(false);
  });

  it('clears nothing unless the student confirms twice', async () => {
    const clearAllData = vi.fn(() => Promise.resolve({ deletedFlights: 0, keptLiveFlight: false }));
    const confirm = vi.spyOn(window, 'confirm').mockReturnValueOnce(true).mockReturnValueOnce(false);
    const page = await showPage(ProfilePage, { syllabus, api: { clearAllData } });
    await page.click('Clear all data');
    expect(confirm).toHaveBeenCalledTimes(2);
    expect(clearAllData).not.toHaveBeenCalled();
    confirm.mockRestore();
  });
});
