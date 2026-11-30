import { TestBed } from '@angular/core/testing';
import { ApiService } from '../api.service';
import { VoiceLine } from '../api/contracts';
import { VoiceLines, groupOf } from './voice-lines';

export const line = (text: string, kind: string, more: Partial<VoiceLine> = {}): VoiceLine => ({
  text, file: text.replace(/\W/g, '').toUpperCase(), engine: false, source: { kind }, ...more,
});

async function list(lines: VoiceLine[], disabled = false) {
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: { courseId: 'sky', speechUrl: () => '/api/speech' } }] });
  const fixture = TestBed.createComponent(VoiceLines);
  fixture.componentRef.setInput('lines', lines);
  fixture.componentRef.setInput('courseId', 'sky');
  fixture.componentRef.setInput('disabled', disabled);
  const added: unknown[] = [];
  const removed: VoiceLine[] = [];
  fixture.componentInstance.add.subscribe((a) => added.push(a));
  fixture.componentInstance.remove.subscribe((l) => removed.push(l));
  const settle = async () => {
    await fixture.whenStable();
    fixture.detectChanges();
  };
  await settle();
  const element = fixture.nativeElement as HTMLElement;
  const rows = () => [...element.querySelectorAll('.line')].map((row) => (row.textContent ?? '').replace(/\s+/g, ' ').trim());
  const press = async (label: string) => {
    [...element.querySelectorAll('button')].find((b) => b.textContent?.trim().startsWith(label))!.click();
    await settle();
  };
  return { fixture, element, rows, press, settle, added, removed };
}

const LINES = [
  line('Climb at seventy five knots.', 'course'),
  line('Flaps up.', 'shared', { source: { kind: 'shared', from: 'first' } }),
  line('Turn left.', 'fallback'),
  line('Level off.', 'other', { source: { kind: 'other', from: 'sky' } }),
  line('Hold it.', 'none'),
  line('Again.', 'piper', { engine: true }),
];

describe('VoiceLines', () => {
  it('puts every source into one of four groups', () => {
    expect(LINES.map(groupOf)).toEqual(['course', 'shared', 'fallback', 'fallback', 'none', 'none']);
  });

  it('shows each line with where its sound comes from and what can be done with it', async () => {
    const { rows } = await list(LINES);

    expect(rows()[0]).toContain('Climb at seventy five knots.');
    expect(rows()[0]).toContain('This voice');
    expect(rows()[0]).toContain('Replace');
    expect(rows()[0]).toContain('Remove');
    expect(rows()[1]).toContain('This voice, from the course first');
    expect(rows()[1]).toContain('Add voice');
    expect(rows()[1]).not.toContain('Remove');
    expect(rows()[3]).toContain('Fallback audio of the course sky');
    expect(rows()[4]).toContain('the browser’s own speech says it');
    expect(rows()[5]).toContain('Again.');
    expect(rows()[5]).toContain('said in every course');
    expect(rows()[5]).toContain('Piper says it when it is needed');
  });

  it('filters by group and by words', async () => {
    const { rows, press, element, settle } = await list(LINES);

    await press('No audio');
    expect(rows()).toHaveLength(2);
    await press('Fallback');
    expect(rows()).toHaveLength(2);
    await press('This voice');
    expect(rows()).toHaveLength(1);

    await press('All');
    const search = element.querySelector<HTMLInputElement>('input[type=search]')!;
    search.value = 'flaps';
    search.dispatchEvent(new Event('input'));
    await settle();
    expect(rows()).toEqual([expect.stringContaining('Flaps up.')]);

    search.value = 'nothing like it';
    search.dispatchEvent(new Event('input'));
    await settle();
    expect(element.textContent).toContain('No line here.');
  });

  it('shows a long course a part at a time', async () => {
    const many = Array.from({ length: 150 }, (_, i) => line(`Line ${i}.`, 'none', { file: `F${i}` }));
    const { rows, press } = await list(many);

    expect(rows()).toHaveLength(30);
    await press('Show more (120 left)');
    expect(rows()).toHaveLength(150);
  });

  it('hands the chosen file and the line to the page, and asks to remove', async () => {
    const { element, added, removed, press } = await list(LINES);
    const picker = element.querySelector<HTMLInputElement>('.line input[type=file]')!;
    const audio = new File(['mp3'], 'take.mp3', { type: 'audio/mpeg' });
    Object.defineProperty(picker, 'files', { value: [audio], configurable: true });
    picker.dispatchEvent(new Event('change'));

    expect(added).toEqual([{ line: LINES[0], audio }]);

    await press('Remove');
    expect(removed).toEqual([LINES[0]]);
  });

  it('keeps the buttons that change something off for a device that only watches', async () => {
    const { element } = await list(LINES, true);

    expect([...element.querySelectorAll<HTMLButtonElement>('.acts button')].every((b) => b.disabled)).toBe(true);
  });
});
