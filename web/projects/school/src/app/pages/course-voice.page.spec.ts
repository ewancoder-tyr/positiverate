import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ApiService } from '../api.service';
import { CourseVoiceResponse, VoiceLine } from '../api/contracts';
import { ControlService } from '../control.service';
import { CourseVoicePage } from './course-voice.page';

const line = (text: string, kind: string): VoiceLine => ({ text, file: text.replace(/\W/g, '').toUpperCase(), engine: false, source: { kind } });

const VOICE: CourseVoiceResponse = {
  courseId: 'sky', title: 'Sky', version: 2, folder: '/school/courses/sky/voice', voices: [{ id: 'us', label: 'American' }, { id: 'mine', label: 'mine' }], voice: 'us', writable: true, rule: 'One mp3 file per line, named by the hash.', maxBytes: 2 * 1024 * 1024,
  lines: [line('Climb.', 'course'), line('Flaps up.', 'shared'), line('Turn left.', 'fallback'), line('Hold it.', 'none'), line('Level off.', 'none')],
  piper: { available: false, problem: 'Piper was not found on this computer.' },
};

async function page(voice: CourseVoiceResponse | Error = VOICE, more: object = {}) {
  const api = {
    courseId: 'ppl',
    courseVoice: vi.fn(() => (voice instanceof Error ? Promise.reject(voice) : Promise.resolve(voice))),
    courseVoiceUrl: (id: string) => `/api/courses/${id}/voice`,
    speechUrl: () => '/api/speech',
    voicing: () => Promise.resolve({ running: false, total: 0, done: 0 }),
    addLineAudio: vi.fn(() => Promise.resolve()),
    removeLineAudio: vi.fn(() => Promise.resolve()),
    ...more,
  };
  TestBed.configureTestingModule({ providers: [provideRouter([]), { provide: ApiService, useValue: api }, { provide: ControlService, useValue: { readOnly: () => false } }] });
  const fixture = TestBed.createComponent(CourseVoicePage);
  fixture.componentRef.setInput('id', 'sky');
  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  return { fixture, element, api, settle, text: () => (element.textContent ?? '').replace(/\s+/g, ' ') };
}

describe('CourseVoicePage', () => {
  it('counts the lines by where their sound comes from, and names the course and its folder', async () => {
    const { element, text, api } = await page();

    expect(api.courseVoice).toHaveBeenCalledWith('sky', null, false, false);
    expect(element.querySelector('h1')!.textContent).toBe('Voice of Sky');
    expect([...element.querySelectorAll('.stats > div')].map((d) => (d.textContent ?? '').replace(/\s+/g, ' ').trim())).toEqual(['Lines5', 'This voice2', 'Fallback only1', 'No audio2']);
    expect(text()).toContain('/school/courses/sky/voice');
    expect(text()).toContain('An update of the course keeps the lines you added');
    expect([...element.querySelectorAll('.voices .pick label')].map((l) => (l.textContent ?? '').replace(/\s+/g, ' ').trim())).toEqual(['American us', 'mine']);
    expect(element.querySelector<HTMLInputElement>('.voices .pick input:checked')!.parentElement!.textContent).toContain('American');
    expect(element.querySelectorAll('.line')).toHaveLength(5);
  });

  it('gives a script what it needs: the lines list, the folder, the rule', async () => {
    const { element } = await page();

    const brief = element.querySelector('.brief')!.textContent ?? '';
    expect(brief).toContain(`GET ${location.origin}/api/courses/sky/voice?voice=us&exact=true`);
    expect(brief).toContain('/school/courses/sky/voice/us');
    expect(brief).toContain('One mp3 file per line, named by the hash.');
    expect(brief).toContain('at most 2 MB');
    expect(brief).toContain(`PUT ${location.origin}/api/courses/sky/voice/line?voice=us&text=`);
  });

  it('sends the mp3 chosen for a line under the spoken text, says so, and reads the lines again', async () => {
    const { element, api, settle, text } = await page();
    const picker = element.querySelectorAll<HTMLInputElement>('.line input[type=file]')[3];
    const audio = new File(['mp3'], 'take.mp3', { type: 'audio/mpeg' });
    Object.defineProperty(picker, 'files', { value: [audio], configurable: true });
    picker.dispatchEvent(new Event('change'));
    await settle();

    expect(api.addLineAudio).toHaveBeenCalledWith('sky', 'us', 'Hold it.', audio);
    expect(api.courseVoice).toHaveBeenCalledTimes(2);
    expect(text()).toContain('Added: the voice “us” now says “Hold it.” with your audio.');
    // From then on the page stays with that voice, whatever this device has chosen to hear.
    expect(api.courseVoice).toHaveBeenLastCalledWith('sky', 'us', false, true);
  });

  it('shows the school\'s reason when a file is refused', async () => {
    const { element, settle, text, api } = await page(VOICE, { addLineAudio: vi.fn(() => Promise.reject(new Error('The file is not an mp3. A line\'s audio must be an mp3 file.'))) });
    const picker = element.querySelector<HTMLInputElement>('.line input[type=file]')!;
    Object.defineProperty(picker, 'files', { value: [new File(['words'], 'notes.txt')], configurable: true });
    picker.dispatchEvent(new Event('change'));
    await settle();

    expect(element.querySelector('.problem')!.textContent).toContain('The file is not an mp3');
    expect(api.courseVoice).toHaveBeenCalledTimes(1);
    expect(text()).not.toContain('Added:');
  });

  it('removes a line from the voice', async () => {
    const { element, api, settle, text } = await page();

    [...element.querySelectorAll<HTMLButtonElement>('.acts button')].find((b) => b.textContent?.trim() === 'Remove')!.click();
    await settle();

    expect(api.removeLineAudio).toHaveBeenCalledWith('sky', 'us', 'Climb.');
    expect(text()).toContain('Removed: “Climb.” is said by the fallback again.');
  });

  it('turns to another voice of the course, and begins a new one by a plain name', async () => {
    const { element, api, settle, text } = await page();

    element.querySelectorAll<HTMLInputElement>('.voices .pick input')[1].dispatchEvent(new Event('change'));
    await settle();
    expect(api.courseVoice).toHaveBeenLastCalledWith('sky', 'mine', false, true);

    const name = element.querySelector<HTMLInputElement>('.voices .begin input')!;
    name.value = 'My Voice';
    element.querySelector<HTMLFormElement>('.voices .begin')!.dispatchEvent(new Event('submit'));
    await settle();
    expect(text()).toContain('lower-case letters, digits, and dashes, at most 32');
    expect(api.courseVoice).toHaveBeenCalledTimes(2);

    name.value = 'gruff';
    element.querySelector<HTMLFormElement>('.voices .begin')!.dispatchEvent(new Event('submit'));
    await settle();
    expect(api.courseVoice).toHaveBeenLastCalledWith('sky', 'gruff', false, true);
  });

  it('has nothing to add a line to while the course has no voice', async () => {
    const { element, text } = await page({ ...VOICE, voices: [], voice: undefined });

    expect(text()).toContain('This course has no voice yet');
    expect([...element.querySelectorAll<HTMLButtonElement>('.line .acts button')].every((b) => b.disabled)).toBe(true);
  });

  it('says so when the course is not installed', async () => {
    const { text } = await page(new Error('Not found.'));

    expect(text()).toContain('Unable: no such course is installed.');
  });
});
