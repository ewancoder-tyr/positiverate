import { ReplaySources } from 'replay';

/**
 * What the school hands the replay library, which calls no API itself. The aircraft's model is served from the library's
 * `public/` folder, which is among the app's assets. The server answers 204 where it has no terrain, and the replay then takes the public tile.
 */
export const SCHOOL_REPLAY_SOURCES: ReplaySources = {
  aircraftModel: 'models/c172p/c172p.glb',
  terrain: {
    tileUrl: (z, x, y) => `api/terrain/${z}/${x}/${y}.png`,
    credit: 'X-Plane',
  },
};
