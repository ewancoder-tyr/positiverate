import { Checklist } from './model';
import { nextIncomplete, progress, view } from './view';

const CHECKLIST: Checklist = {
  id: 'quick',
  title: 'Quick',
  summary: '',
  groups: [
    {
      id: 'ground',
      title: 'On ground',
      lists: [
        {
          id: 'start',
          title: 'Start',
          items: [
            { item: 'Avionics switches', action: 'OFF', variants: { steam: { item: 'Avionics master' } } },
            { item: 'Standby battery', action: 'ARM', variants: { steam: null } },
            { item: 'Beacon', action: 'ON', detail: 'Warns anyone nearby.' },
          ],
        },
        { id: 'taxi', title: 'Taxi', items: [{ item: 'Brakes', action: 'CHECK' }] },
      ],
    },
    {
      id: 'air',
      title: 'In flight',
      lists: [{ id: 'climb', title: 'Climb', items: [{ item: 'Flaps', action: 'UP' }] }],
    },
  ],
};

const read = (variant?: string, marked: string[] = []) =>
  view(CHECKLIST, 'c172s/quick', variant, (key) => marked.includes(key));

describe('a checklist as one variant reads it', () => {
  it('reads every line as written when no variant says otherwise', () => {
    const start = read('g1000')[0]!.lists[0]!;

    expect(start.lines.map((line) => line.item)).toEqual(['Avionics switches', 'Standby battery', 'Beacon']);
  });

  it('takes the wording of the chosen variant and leaves out what it does not have', () => {
    const start = read('steam')[0]!.lists[0]!;

    expect(start.lines.map((line) => [line.item, line.action])).toEqual([
      ['Avionics master', 'OFF'],
      ['Beacon', 'ON'],
    ]);
  });

  it('keeps a mark on its line when the variant changes', () => {
    const beacon = 'c172s/quick/start/2';

    expect(read('g1000', [beacon])[0]!.lists[0]!.lines[2]!.done).toBe(true);
    expect(read('steam', [beacon])[0]!.lists[0]!.lines[1]!.done).toBe(true);
  });

  it('counts only the lines the variant has', () => {
    const marked = ['c172s/quick/start/0', 'c172s/quick/start/1', 'c172s/quick/start/2'];

    expect(progress(read('steam', marked))).toEqual({ checked: 2, total: 4 });
    expect(read('steam', marked)[0]!.lists[0]!.complete).toBe(true);
    expect(read('steam', marked)[0]!.complete).toBe(1);
  });
});

describe('the list to run next', () => {
  it('is the first with something left', () => {
    expect(nextIncomplete(read())).toBe('start');
    expect(nextIncomplete(read(undefined, ['c172s/quick/start/0', 'c172s/quick/start/1', 'c172s/quick/start/2']))).toBe(
      'taxi',
    );
  });

  it('is looked for after the list just finished, into the next group', () => {
    expect(nextIncomplete(read(undefined, ['c172s/quick/taxi/0']), 'taxi')).toBe('climb');
  });

  it('comes back to a list skipped earlier', () => {
    expect(nextIncomplete(read(undefined, ['c172s/quick/climb/0']), 'climb')).toBe('start');
  });

  it('is none when everything is checked', () => {
    const all = [0, 1, 2].map((i) => `c172s/quick/start/${i}`).concat('c172s/quick/taxi/0', 'c172s/quick/climb/0');

    expect(nextIncomplete(read(undefined, all), 'climb')).toBeNull();
  });
});
