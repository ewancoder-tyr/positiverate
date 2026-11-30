import { ComponentFixture, TestBed } from '@angular/core/testing';
import { describe, expect, it } from 'vitest';
import { FlightReplay } from './flight-replay';
import { PassingPreferences } from './replay-host';
import { ReplaySample } from './replay-sample';

globalThis.ResizeObserver ??= class {
  observe = () => undefined;
  unobserve = () => undefined;
  disconnect = () => undefined;
};

const at = (simTimeS: number): ReplaySample => ({ simTimeS, latitudeDeg: 40, longitudeDeg: -100 + simTimeS / 1e5, altitudeFtMsl: 3000 });

async function show(inputs: Record<string, unknown>): Promise<{ fixture: ComponentFixture<FlightReplay>; element: HTMLElement; settle: () => Promise<void> }> {
  TestBed.resetTestingModule();
  const fixture = TestBed.createComponent(FlightReplay);
  for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
  const settle = async () => {
    for (let i = 0; i < 2; i++) {
      await fixture.whenStable();
      await new Promise((resolve) => setTimeout(resolve));
      fixture.detectChanges();
    }
  };
  await settle();
  return { fixture, element: fixture.nativeElement as HTMLElement, settle };
}

const text = (element: Element | null) => (element?.textContent ?? '').replace(/\s+/g, ' ').trim();
const box = (element: HTMLElement, label: string) => [...element.querySelectorAll('label.toggle')].find((l) => text(l) === label)!.querySelector('input')!;

describe('FlightReplay', () => {
  it('waits for its flight without a word, and says so when the host could not get it', async () => {
    const waiting = await show({});
    expect(waiting.element.querySelector('section.replay > p.muted:not(.small)')).toBeNull();
    expect(text(waiting.element.querySelector('h2'))).toBe('Replay');

    waiting.fixture.componentRef.setInput('unavailable', true);
    await waiting.settle();
    expect(text(waiting.element.querySelector('section.replay > p.muted:not(.small)'))).toBe('The flight could not be loaded for the replay. Reload the page to try again.');
  });

  it('says so when the flight has no path to show', async () => {
    const page = await show({ flight: [at(100)] });
    expect(text(page.element.querySelector('section.replay > p.muted:not(.small)'))).toBe('This recording has no position data to replay.');
  });

  it('takes a flight that arrives later, and keeps to the first one it was given', async () => {
    const page = await show({ flight: null });
    page.fixture.componentRef.setInput('flight', [at(100)]);
    await page.settle();
    expect(text(page.element.querySelector('section.replay > p.muted:not(.small)'))).toBe('This recording has no position data to replay.');
  });

  it('opens with the choices its host kept, and hands each change back to be kept', async () => {
    const kept = new PassingPreferences();
    kept.save('replay.forces', false);
    kept.save('replay.imagery', 'streets');
    kept.save('replay.mapOpacity', 35);
    const page = await show({ preferences: kept });
    expect(box(page.element, 'Forces').checked).toBe(false);
    expect(box(page.element, 'Weather').checked).toBe(true);
    expect(text(page.element.querySelector('[aria-label="Map"] button.on'))).toBe('Streets');
    expect(text(page.element.querySelector('.map-opacity span'))).toBe('35%');

    box(page.element, 'Weather').click();
    await page.settle();
    expect(kept.flag('replay.weather', true)).toBe(false);
    [...page.element.querySelectorAll<HTMLButtonElement>('[aria-label="Map"] button')].find((b) => text(b) === 'Satellite')!.click();
    await page.settle();
    expect(kept.text('replay.imagery')).toBe('satellite');
    // Each imagery keeps its own strength: the photographs are at full strength until changed.
    expect(text(page.element.querySelector('.map-opacity span'))).toBe('100%');
  });

  it('opens on the defaults where its host keeps nothing: every layer on, photographs at full strength', async () => {
    const page = await show({});
    expect([...page.element.querySelectorAll<HTMLInputElement>('label.toggle input')].map((i) => i.checked)).toEqual([true, true, true, true, true, true]);
    expect(text(page.element.querySelector('[aria-label="Map"] button.on'))).toBe('Satellite');
    expect(text(page.element.querySelector('.map-opacity span'))).toBe('100%');
  });
});
