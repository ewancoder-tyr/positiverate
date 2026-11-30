import { TestBed } from '@angular/core/testing';
import { ApiService } from '../api.service';
import { PiperStatus, VoicingState } from '../api/contracts';
import { VoicePiper } from './voice-piper';

const FOUND: PiperStatus = { available: true, piper: '/usr/bin/piper-tts', model: '/voices/en_US-ryan-medium.onnx', encoder: '/usr/bin/lame' };
const IDLE: VoicingState = { running: false, total: 0, done: 0 };

async function piper(status: PiperStatus, states: VoicingState[] = [IDLE], more: object = {}) {
  const answers = [...states];
  const api = {
    voicing: vi.fn(() => Promise.resolve(answers.length > 1 ? answers.shift()! : answers[0])),
    voiceWithPiper: vi.fn(() => Promise.resolve<VoicingState>({ courseId: 'sky', running: true, total: 12, done: 0 })),
    stopVoicing: vi.fn(() => Promise.resolve<VoicingState>({ courseId: 'sky', running: false, total: 12, done: 4, message: 'Stopped after 4 of 12 lines.' })),
    ...more,
  };
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: api }] });
  const fixture = TestBed.createComponent(VoicePiper);
  fixture.componentRef.setInput('courseId', 'sky');
  fixture.componentRef.setInput('piper', status);
  fixture.componentRef.setInput('silent', 12);
  let made = 0;
  let looked = 0;
  fixture.componentInstance.made.subscribe(() => made++);
  fixture.componentInstance.look.subscribe(() => looked++);
  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const press = async (label: string) => {
    [...element.querySelectorAll('button')].find((b) => b.textContent?.trim().startsWith(label))!.click();
    await settle();
  };
  return { fixture, element, api, settle, press, text: () => (element.textContent ?? '').replace(/\s+/g, ' '), made: () => made, looked: () => looked };
}

describe('VoicePiper', () => {
  afterEach(() => vi.useRealTimers());

  it('says what to install and where to set it when the school found no Piper, and offers no way to set a path', async () => {
    const { text, element, press, looked } = await piper({ available: false, problem: 'Piper was not found on this computer.' });

    expect(text()).toContain('Piper was not found on this computer.');
    expect(text()).toContain('Linux:');
    expect(text()).toContain('Windows:');
    expect(text()).toContain('Piper may not work on a Mac');
    expect(text()).toContain('Speech:PiperPath');
    expect(text()).toContain('They can’t be set from this page.');
    expect(element.querySelector('input')).toBeNull();
    expect(text()).not.toContain('Voice the missing lines');

    await press('Look for Piper again');
    expect(looked()).toBe(1);
  });

  it('offers to voice the missing lines, names the Piper and the voice in use, and says whose the licence is', async () => {
    const { text, press, api } = await piper(FOUND);

    expect(text()).toContain('Voice the missing lines with Piper (12)');
    expect(text()).not.toContain('Or every line');
    expect(text()).toContain('/usr/bin/piper-tts');
    expect(text()).toContain('en_US-ryan-medium.onnx');
    expect(text()).toContain('check it before you share');

    await press('Voice the missing lines');
    expect(api.voiceWithPiper).toHaveBeenCalledWith('sky');
  });

  it('shows how far the voicing is, tells the page when lines were made, and says how it ended', async () => {
    const { text, api, made, element, fixture } = await piper(FOUND, [
      IDLE,
      { courseId: 'sky', running: true, total: 12, done: 5 },
      { courseId: 'sky', running: false, total: 12, done: 12, message: 'Made the audio of 12 lines.' },
    ]);
    // From here the clock is the test's: the page asks again a second after each answer.
    vi.useFakeTimers();
    const pass = async (ms: number) => {
      await vi.advanceTimersByTimeAsync(ms);
      fixture.detectChanges();
    };

    [...element.querySelectorAll('button')].find((b) => b.textContent?.trim().startsWith('Voice the missing lines'))!.click();
    await pass(0);
    expect(api.voiceWithPiper).toHaveBeenCalledWith('sky');
    expect(text()).toContain('Speaking: 0 of 12 lines.');
    expect(element.querySelector('[role=progressbar]')).not.toBeNull();

    await pass(1000);
    expect(text()).toContain('Speaking: 5 of 12 lines.');
    expect(made()).toBe(1);

    await pass(1000);
    expect(text()).toContain('Made the audio of 12 lines.');
    expect(made()).toBe(2);
    expect(text()).toContain('Voice the missing lines');
  });

  it('stops the voicing when asked, and shows why one could not start', async () => {
    const { text, press, api } = await piper(FOUND, [{ courseId: 'sky', running: true, total: 12, done: 3 }]);

    await press('Stop');
    expect(api.stopVoicing).toHaveBeenCalled();
    expect(text()).toContain('Stopped after 4 of 12 lines.');

    TestBed.resetTestingModule();
    const busy = await piper(FOUND, [IDLE], { voiceWithPiper: () => Promise.reject(new Error('End the exercise in progress before voicing a course.')) });
    await busy.press('Voice the missing lines');
    expect(busy.text()).toContain('End the exercise in progress');
  });
});
