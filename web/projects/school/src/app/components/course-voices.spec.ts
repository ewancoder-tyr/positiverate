import { TestBed } from '@angular/core/testing';
import { ApiService } from '../api.service';
import { CourseVoiceChoice } from '../api/contracts';
import { ControlService } from '../control.service';
import { InstructorVoice } from '../instructor-voice.service';
import { LineSound, LineSounds } from '../line-sound';
import { CourseVoices } from './course-voices';

const CHRIS: CourseVoiceChoice = { id: 'us', label: 'Chris (American)', state: 'installed', default: true, sample: true };
const CHARLOTTE: CourseVoiceChoice = { id: 'uk', label: 'Charlotte (British)', state: 'download', default: false, sample: true, size: 3_900_000, lines: 456 };
const PIPER: CourseVoiceChoice = { id: 'piper', label: 'Piper (synthetic)', state: 'synthetic', default: false, sample: true };

async function shown(voices: CourseVoiceChoice[] = [CHRIS, CHARLOTTE, PIPER], more: object = {}) {
  let list = voices;
  const api = {
    courseVoices: vi.fn(() => Promise.resolve(list)),
    voiceSampleUrl: (course: string, voice: string) => `/api/courses/${course}/voices/${voice}/sample`,
    installVoice: vi.fn(() => Promise.resolve({ voiceId: 'uk', lines: 456 })),
    removeVoice: vi.fn(() => Promise.resolve()),
    courseId: 'on-show',
    ...more,
  };
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: api }, { provide: ControlService, useValue: { readOnly: () => false } }] });
  const started: { src: string; stopped: boolean; onended: (() => void) | null }[] = [];
  vi.spyOn(TestBed.inject(LineSounds), 'open').mockImplementation((src) => {
    const sound = { src, stopped: false, onended: null as (() => void) | null, onerror: null, play: () => Promise.resolve(), stop: () => { sound.stopped = true; } };
    started.push(sound);
    return sound as unknown as LineSound;
  });
  const fixture = TestBed.createComponent(CourseVoices);
  fixture.componentRef.setInput('course', 'sky');
  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const rows = () => [...element.querySelectorAll('.voice')].map((row) => (row.textContent ?? '').replace(/\s+/g, ' ').trim());
  const button = (row: number, text: string) => [...element.querySelectorAll('.voice')[row].querySelectorAll('button')].find((b) => b.textContent!.includes(text))!;
  return { element, api, settle, rows, button, started, radios: () => [...element.querySelectorAll<HTMLInputElement>('input')], become: (next: CourseVoiceChoice[]) => (list = next) };
}

describe('CourseVoices', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.resetTestingModule();
  });

  afterEach(() => vi.restoreAllMocks());

  it('lists the voices of its course: the one it came with chosen, one to download that cannot be chosen yet, the synthetic one', async () => {
    const { api, rows, radios } = await shown();

    expect(api.courseVoices).toHaveBeenCalledWith('sky');
    expect(rows()).toEqual(['Chris (American) Listen', 'Charlotte (British) Listen Download · 4 MB', 'Piper (synthetic) Listen']);
    expect(radios().map((radio) => [radio.checked, radio.disabled])).toEqual([[true, false], [false, true], [false, false]]);
  });

  it('plays the sample of a voice, one at a time, and stops it when asked again', async () => {
    const { button, started, settle, rows } = await shown();

    button(1, 'Listen').click();
    await settle();
    expect(started.map((sound) => sound.src)).toEqual(['/api/courses/sky/voices/uk/sample']);
    expect(rows()[1]).toContain('Stop');

    button(0, 'Listen').click();
    await settle();
    expect(started[0].stopped).toBe(true);
    expect(started[1].src).toBe('/api/courses/sky/voices/us/sample');

    button(0, 'Stop').click();
    await settle();
    expect(started[1].stopped).toBe(true);
    expect(started).toHaveLength(2);
    expect(rows()[0]).toContain('Listen');
  });

  it('downloads a voice, which can then be chosen, and keeps the choice for its course', async () => {
    const { api, button, become, settle, rows, radios } = await shown();
    become([CHRIS, { ...CHARLOTTE, state: 'installed', size: undefined, removable: true }, PIPER]);

    button(1, 'Download').click();
    await settle();

    expect(api.installVoice).toHaveBeenCalledWith('sky', 'uk');
    expect(rows()[1]).toBe('Charlotte (British) ListenRemove');
    // Downloading a voice does not choose it.
    expect(radios().map((radio) => radio.checked)).toEqual([true, false, false]);

    radios()[1].click();
    await settle();
    expect(TestBed.inject(InstructorVoice).voiceOf('sky')).toBe('uk');
    expect(TestBed.inject(InstructorVoice).voiceOf('sea')).toBeNull();
    expect(radios().map((radio) => radio.checked)).toEqual([false, true, false]);
  });

  it('says why a voice could not be downloaded', async () => {
    const installVoice = vi.fn(() => Promise.reject(new Error('The catalog has this voice for another version.')));
    const { button, settle, element } = await shown([CHRIS, CHARLOTTE, PIPER], { installVoice });

    button(1, 'Download').click();
    await settle();

    expect(element.querySelector('.problem')!.textContent).toContain('another version');
    expect(button(1, 'Download').disabled).toBe(false);
  });

  it('removes a downloaded voice only after asking', async () => {
    const { api, button, settle } = await shown([CHRIS, { ...CHARLOTTE, state: 'installed', removable: true }, PIPER]);
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);

    button(1, 'Remove').click();
    await settle();
    expect(api.removeVoice).not.toHaveBeenCalled();

    confirm.mockReturnValue(true);
    button(1, 'Remove').click();
    await settle();
    expect(api.removeVoice).toHaveBeenCalledWith('sky', 'uk');
    expect(api.courseVoices).toHaveBeenCalledTimes(2);
  });

  it('offers nothing where there is only the synthetic voice', async () => {
    const { element } = await shown([PIPER]);
    expect(element.querySelector('input')).toBeNull();
  });
});
