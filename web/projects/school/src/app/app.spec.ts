import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ApiService } from './api.service';
import { LiveState } from './api/contracts';
import { App } from './app';
import { InstructorVoice } from './instructor-voice.service';
import { LiveService } from './live.service';
import { ProgressService } from './progress.service';
import { SyllabusService } from './syllabus.service';
import { FakeLive, realSyllabus, studentServer } from './testing/page.spec-helper';
import { SHOW_THEORY } from './features';

@Component({ template: '' })
class Blank {}

const syllabus = realSyllabus();
const main = syllabus.lessons;

describe('App', () => {
  let live: FakeLive;
  let api: ApiService;

  beforeEach(() => {
    localStorage.clear();
    live = new FakeLive();
    api = Object.assign(new ApiService(), studentServer(), { takeControl: vi.fn(() => Promise.resolve()), releaseControl: vi.fn(() => Promise.resolve()) });
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideRouter([{ path: '**', component: Blank }]), { provide: ApiService, useValue: api }, { provide: LiveService, useValue: live }],
    });
    TestBed.inject(SyllabusService).use(syllabus);
  });

  async function at(url: string, done: string[] = []): Promise<HTMLElement> {
    for (const id of done) await api.setLessonDone(id, true);
    await TestBed.inject(ProgressService).load();
    const fixture = TestBed.createComponent(App);
    await TestBed.inject(Router).navigateByUrl(url);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  const current = (element: HTMLElement) => [...element.querySelectorAll('nav a[aria-current="page"]')].map((a) => a.textContent);

  it('links every part of the site and counts the lessons done', async () => {
    const element = await at('/', [main[0].id]);
    expect([...element.querySelectorAll('nav a')].map((a) => a.getAttribute('href'))).toEqual(['/', '/plan', '/practice', ...(SHOW_THEORY ? ['/theory'] : []), '/checklists', '/logbook', '/reference', '/profile']);
    expect(element.querySelector('.count')?.textContent).toBe(`1/${main.length}`);
  });

  it('lights up the tab of the page shown', async () => {
    expect(current(await at('/'))).toEqual(['Home']);
    expect(current(await at('/plan/2'))).toEqual(['Flight plan']);
    expect(current(await at('/checklists'))).toEqual(['Checklists']);
    if (SHOW_THEORY) expect(current(await at('/theory/lift'))).toEqual(['Theory']);
    expect(current(await at('/welcome'))).toEqual(['Home']);
  });

  it('lights up the flight plan on a lesson and on its debrief', async () => {
    expect(current(await at(`/exercises/${main[0].id}`))).toEqual(['Flight plan']);
    expect(current(await at('/attempts/a1'))).toEqual(['Flight plan']);
  });

  it('lights up Practice on a practice lesson', async () => {
    expect(current(await at('/practice'))).toEqual(['Practice']);
    expect(current(await at('/exercises/braking'))).toEqual(['Practice']);
  });

  it('offers the controls, shows who has them, and gives them back', async () => {
    const element = await at('/');
    const control = () => element.querySelector('.control')!;
    const show = async (state: LiveState) => {
      live.state.set(state);
      TestBed.tick();
      await new Promise((resolve) => setTimeout(resolve));
    };

    await show({ connected: false, control: { held: false, mine: false } });
    expect(control().textContent).toBe('Take control');
    (control() as HTMLElement).click();
    expect(api.takeControl).toHaveBeenCalled();

    await show({ connected: false, control: { held: true, mine: true, holderName: 'a Linux computer' } });
    expect(control().textContent).toBe('In control · Release');
    (control() as HTMLElement).click();
    expect(api.releaseControl).toHaveBeenCalled();

    await show({ connected: false, control: { held: true, mine: false, holderName: 'an Android tablet' } });
    expect(control().textContent).toBe('Read-only');
    expect(control().tagName).toBe('SPAN');
    expect(control().getAttribute('title')).toContain('an Android tablet');
  });

  it('speaks the instructor on every page, so a flight begun on another device is heard here', async () => {
    const hear = vi.spyOn(TestBed.inject(InstructorVoice), 'hear');
    await at('/logbook');
    live.state.set({ connected: true, flightId: 'f1', prompts: [{ number: 1, text: 'Hold this attitude.', press: 0 }] });
    TestBed.tick();
    expect(hear).toHaveBeenCalledWith('f1', [{ number: 1, text: 'Hold this attitude.', press: 0 }], 0, undefined);
  });
});
