import { Checklist, Variant } from '../checklist';
import c172s from '../../library/c172s/aircraft.json';
import c172sFull from '../../library/c172s/full.json';
import c172sProcedures from '../../library/c172s/procedures.json';
import c172sQuick from '../../library/c172s/quick.json';

export interface Aircraft {
  id: string;
  name: string;
  /** The first is shown until the pilot chooses. */
  variants?: Variant[];
  checklists: Checklist[];
}

/** An aircraft as its `aircraft.json` describes it: its checklists by id, in the order they are offered. */
interface AircraftFile {
  id: string;
  name: string;
  variants?: Variant[];
  checklists: string[];
}

/**
 * The checklists that come with the app (the `library` folder). They are compiled in, so an installed app has
 * them all with no network. A new aircraft or checklist is a file there and a line here; library.spec.ts
 * fails when the two disagree.
 */
export const LIBRARY: readonly Aircraft[] = [aircraft(c172s, [c172sQuick, c172sFull, c172sProcedures])];

function aircraft(file: AircraftFile, checklists: Checklist[]): Aircraft {
  const { checklists: order, ...rest } = file;
  return { ...rest, checklists: order.flatMap((id) => checklists.filter((checklist) => checklist.id === id)) };
}

export const findAircraft = (id: string): Aircraft | undefined => LIBRARY.find((one) => one.id === id);
